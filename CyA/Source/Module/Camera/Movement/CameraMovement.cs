using CyA.Source.Module.Configuration.Settings;
using CyA.Source.Module.Input.Handle;
using TKingEngine.API.Core.Game;
using TKingEngine.API.Module.Camera;
using TKingEngine.API.Module.Cursor.Modes;
using TKingEngine.API.Module.Input;
using TKingEngine.API.Module.Input.Action.Handle;
using TKingEngine.API.Module.Window;
using TKingEngine.Mathematics.Albredo;
using TKingEngine.Mathematics.Albredo.Vector2;
using TKingEngine.Mathematics.Albredo.Vector3;

namespace CyA.Source.Module.Camera.Movement;

/// <summary>
/// Owns camera movement: velocity with acceleration/deceleration, look smoothing, and the
/// input gating that follows window focus and cursor lock.
/// </summary>
/// <remarks>
/// <para>
/// Time is consumed explicitly through the engine's <c>ITime.DeltaTime</c> supplied by the
/// game context; this class performs no time management of its own.
/// </para>
/// <para>
/// Window-mode transitions are orchestrated by the game; the still-pending transition is
/// passed in per update and the updated pending value is returned, so the game keeps ownership
/// of the window lifecycle while this class owns the camera's reaction to it.
/// </para>
/// </remarks>
internal sealed class CameraMovement
{
    private const float MaxSpeed = 8f;
    private const float SprintMultiplier = 2.5f;
    private const float VerticalSpeed = 6f;
    private const float HorizontalAccelerationRate = 12f;
    private const float HorizontalDecelerationRate = 6f;
    private const float VerticalAccelerationRate = 20f;
    private const float VerticalDecelerationRate = 9f;
    private const float CameraLookSmoothing = 18f;

    private Vec3F<float> _velocity;
    private Vec2F<float> _smoothedLookDelta;
    private bool _cameraInputBlocked;
    private CameraInputConfiguration _cameraInputConfiguration = new();

    /// <summary>The current movement velocity (read-only diagnostic view).</summary>
    public Vec3F<float> Velocity => _velocity;

    /// <summary>The current smoothed look delta (read-only diagnostic view).</summary>
    public Vec2F<float> SmoothedLookDelta => _smoothedLookDelta;

    /// <summary>True while camera input is blocked (window transition, focus loss, or cursor unlock).</summary>
    public bool IsInputBlocked => _cameraInputBlocked;

    /// <summary>Applies a camera input configuration.</summary>
    public void Configure(CameraInputConfiguration configuration) => _cameraInputConfiguration = configuration;

    /// <summary>Derives the engine camera input configuration from CyA settings.</summary>
    public static CameraInputConfiguration CreateInputConfiguration(CyASettings settings)
        => new()
        {
            InvertX = settings.Camera.InvertX,
            InvertY = settings.Camera.InvertY
        };

    /// <summary>
    /// Runs one camera update.
    /// </summary>
    /// <param name="game">The engine context supplying camera, input, cursor, window, and time.</param>
    /// <param name="camera">The current camera settings (sensitivity).</param>
    /// <param name="pendingWindowMode">The window transition still in progress, if any.</param>
    /// <returns>
    /// The window transition that is still pending after this update, or <c>null</c> when no
    /// transition is active (including the frame on which a pending transition completes).
    /// </returns>
    public WindowMode? Update(IGameContext game, CameraSettings camera, WindowMode? pendingWindowMode)
    {
        if (pendingWindowMode is WindowMode pendingMode)
        {
            if (game.Window.Mode != pendingMode)
            {
                _velocity = Vec3F<float>.Zero;
                _smoothedLookDelta = Vec2F<float>.Zero;
                game.Input.MouseDeltaControl();
                _cameraInputBlocked = true;
                return pendingMode;
            }

            _velocity = Vec3F<float>.Zero;
            _smoothedLookDelta = Vec2F<float>.Zero;
            game.Input.MouseDeltaControl();
            _cameraInputBlocked = false;
            return null;
        }

        bool inputAllowed = game.Window.IsFocused
                          && game.Cursor.GetCursorMode() == CursorMode.Locked;
        if (!inputAllowed)
        {
            _velocity = Vec3F<float>.Zero;
            _smoothedLookDelta = Vec2F<float>.Zero;

            if (!_cameraInputBlocked)
            {
                game.Input.MouseDeltaControl();
                _cameraInputBlocked = true;
            }

            return null;
        }

        if (_cameraInputBlocked)
        {
            game.Input.MouseDeltaControl();
            _cameraInputBlocked = false;
            return null;
        }

        float forward = Axis(game.Input, GameplayHandles.MoveForward, GameplayHandles.MoveBackward);
        float right = Axis(game.Input, GameplayHandles.MoveRight, GameplayHandles.MoveLeft);
        float up = Axis(game.Input, GameplayHandles.MoveUp, GameplayHandles.MoveDown);

        Vec3F<float> groundForward = ProjectToGround(
            game.Camera.Rotation.RotateVector(-Vec3F<float>.UnitZ));
        Vec3F<float> groundRight = ProjectToGround(
            game.Camera.Rotation.RotateVector(Vec3F<float>.UnitX));

        float horizontalLength = MathF.Sqrt(forward * forward + right * right);
        if (horizontalLength > 1f)
        {
            forward /= horizontalLength;
            right /= horizontalLength;
        }

        Vec3F<float> targetVelocity =
            (groundForward * forward + groundRight * right)
            * (game.Input.IsActionHeld(GameplayHandles.Sprint)
                ? MaxSpeed * SprintMultiplier
                : MaxSpeed)
            + Vec3F<float>.UnitY * (up * VerticalSpeed);

        float deltaTime = (float)Math.Max(0d, game.Time.DeltaTime);
        _velocity = new Vec3F<float>(
            Approach(
                _velocity.X,
                targetVelocity.X,
                deltaTime,
                HorizontalAccelerationRate,
                HorizontalDecelerationRate),
            Approach(
                _velocity.Y,
                targetVelocity.Y,
                deltaTime,
                VerticalAccelerationRate,
                VerticalDecelerationRate),
            Approach(
                _velocity.Z,
                targetVelocity.Z,
                deltaTime,
                HorizontalAccelerationRate,
                HorizontalDecelerationRate));
        game.Camera.Move(_velocity * deltaTime);

        float smoothing = 1f - MathF.Exp(-CameraLookSmoothing * deltaTime);
        float yawSign = _cameraInputConfiguration.InvertX ? 1f : -1f;
        float pitchSign = _cameraInputConfiguration.InvertY ? 1f : -1f;

        Vec2F<float> targetLookDelta = new(
            (float)game.Input.MouseDelta.X * camera.Sensitivity * yawSign,
            (float)game.Input.MouseDelta.Y * camera.Sensitivity * pitchSign);
        _smoothedLookDelta = Vec2F<float>.Lerp(
            _smoothedLookDelta,
            targetLookDelta,
            smoothing);

        game.Camera.RotateYaw(
            _smoothedLookDelta.X);
        game.Camera.RotatePitch(
            _smoothedLookDelta.Y);
        return null;
    }

    private static float Axis(IInput input, InputActionHandle positive, InputActionHandle negative)
        => (input.IsActionHeld(positive) ? 1f : 0f)
         - (input.IsActionHeld(negative) ? 1f : 0f);

    private static float Approach(
        float current,
        float target,
        float deltaTime,
        float accelerationRate,
        float decelerationRate)
    {
        float rate = MathF.Abs(target) > 0.0001f
            ? accelerationRate
            : decelerationRate;
        float interpolation = 1f - MathF.Exp(-rate * deltaTime);
        return current + (target - current) * interpolation;
    }

    private static Vec3F<float> ProjectToGround(Vec3F<float> direction)
        => new Vec3F<float>(direction.X, 0f, direction.Z).Normalize();
}