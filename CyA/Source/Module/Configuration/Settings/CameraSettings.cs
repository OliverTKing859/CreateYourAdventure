namespace CyA.Source.Module.Configuration.Settings
{
    internal sealed class CameraSettings
    {
        public CameraSettings(bool invertX, bool invertY, float sensitivity)
        {
            InvertX = invertX;
            InvertY = invertY;
            Sensitivity = sensitivity;
        }

        public bool InvertX { get; set; }
        public bool InvertY { get; set; }
        public float Sensitivity { get; set; }
    }
}
