using System;

namespace JqbClipboard.Core
{
    public struct PlacementPoint
    {
        public int X;
        public int Y;

        public PlacementPoint(int x, int y)
        {
            X = x;
            Y = y;
        }
    }

    /// <summary>
    /// 面板跟随光标的定位算法：默认出现在光标右下方，靠边时翻转到反方向，
    /// 最后再夹取到工作区内，保证面板始终完整可见（支持多显示器负坐标）。
    /// </summary>
    public static class PanelPlacement
    {
        public const int DefaultOffset = 12;

        public static PlacementPoint Place(
            int cursorX,
            int cursorY,
            int panelWidth,
            int panelHeight,
            int areaLeft,
            int areaTop,
            int areaWidth,
            int areaHeight,
            int offset)
        {
            if (panelWidth < 0)
            {
                panelWidth = 0;
            }
            if (panelHeight < 0)
            {
                panelHeight = 0;
            }
            if (offset < 0)
            {
                offset = 0;
            }

            int areaRight = areaLeft + areaWidth;
            int areaBottom = areaTop + areaHeight;

            int x = cursorX + offset;
            int y = cursorY + offset;

            // 右侧放不下就翻到光标左边，下方放不下就翻到上方。
            if (x + panelWidth > areaRight)
            {
                x = cursorX - offset - panelWidth;
            }
            if (y + panelHeight > areaBottom)
            {
                y = cursorY - offset - panelHeight;
            }

            // 翻转后仍越界时，夹取到工作区内。
            if (x + panelWidth > areaRight)
            {
                x = areaRight - panelWidth;
            }
            if (y + panelHeight > areaBottom)
            {
                y = areaBottom - panelHeight;
            }
            if (x < areaLeft)
            {
                x = areaLeft;
            }
            if (y < areaTop)
            {
                y = areaTop;
            }

            return new PlacementPoint(x, y);
        }
    }
}
