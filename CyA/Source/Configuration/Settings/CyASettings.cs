using System.Collections.Generic;
using CyA.Source.Configuration;

namespace CyA.Source.Configuration.Settings
{
    internal sealed class CyASettings : TKingEngine.API.Core.Game.IGameConfiguration
    {
        public CyASettings(CameraSettings camera)
        {
            Camera = camera;
        }

        public CameraSettings Camera { get; }

        public IReadOnlyDictionary<string, object?> Values
            => new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["camera"] = new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["invert_x"] = Camera.InvertX,
                    ["invert_y"] = Camera.InvertY,
                    ["sensitivity"] = Camera.Sensitivity
                }
            };

        public bool TryGet<T>(string section, string key, out T value)
        {
            value = default!;
            if (!string.Equals(section, "camera", StringComparison.OrdinalIgnoreCase))
                return false;

            object? raw = key.ToLowerInvariant() switch
            {
                "invert_x" => Camera.InvertX,
                "invert_y" => Camera.InvertY,
                "sensitivity" => Camera.Sensitivity,
                _ => null
            };

            if (raw is T typed)
            {
                value = typed;
                return true;
            }

            return false;
        }

        public static CyASettings Defaults
            => new(new CameraSettings(false, false, 0.0025f));

        public static CyASettings From(TKingEngine.API.Core.Game.IGameConfiguration settings)
        {
            bool invertX = settings.TryGet("camera", "invert_x", out bool configuredInvertX)
                && configuredInvertX;
            bool invertY = settings.TryGet("camera", "invert_y", out bool configuredInvertY)
                && configuredInvertY;
            float sensitivity = settings.TryGet("camera", "sensitivity", out float configuredSensitivity)
                ? configuredSensitivity
                : 0.0025f;

            if (sensitivity <= 0f)
                throw new InvalidOperationException(
                    "Camera sensitivity must be greater than zero.");

            return new CyASettings(new CameraSettings(invertX, invertY, sensitivity));
        }
    }
}
