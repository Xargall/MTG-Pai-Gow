namespace MtgPaiGow.Core
{
    /// <summary>Converts a safe-area rectangle (pixels, origin bottom-left) to normalised anchors, without Unity types.</summary>
    public static class SafeArea
    {
        /// <summary>
        /// Anchors of the safe area within the screen. A screen size of zero gives the full screen.
        /// Usage: <c>var a = SafeArea.Anchors(area.x, area.y, area.width, area.height, Screen.width, Screen.height);</c>
        /// </summary>
        public static (float minX, float minY, float maxX, float maxY) Anchors(float x, float y, float width, float height, float screenWidth, float screenHeight)
        {
            if (screenWidth <= 0f || screenHeight <= 0f) return (0f, 0f, 1f, 1f);
            return (x / screenWidth, y / screenHeight, (x + width) / screenWidth, (y + height) / screenHeight);
        }
    }
}
