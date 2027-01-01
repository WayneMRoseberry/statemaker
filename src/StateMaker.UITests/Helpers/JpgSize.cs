using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers;

/// <summary>Works out from the drawing whether a JPG of it is over the limits of the viewer.</summary>
public static class JpgSize
{
    // The limits that the viewer's usage guide and its developers give.
    private const double MostPixels = 50e6;
    private const double LongestSide = 32767;

    // The labels and curves of arrows can add this much to the size of the states, at 1x.
    private const double ExtraWidth = 400;
    private const double ExtraHeight = 100;

    /// <summary>
    /// Returns null when it is too close to tell, because the places of the labels are not known.
    /// </summary>
    public static bool? IsTooLarge(DrawnGraph drawn, int scale)
    {
        ArgumentNullException.ThrowIfNull(drawn);
        var nodes = drawn.Nodes;
        var width = (nodes.Max(n => n.X + n.Width / 2) - nodes.Min(n => n.X - n.Width / 2)) / drawn.View.Zoom;
        var height = (nodes.Max(n => n.Y + n.Height / 2) - nodes.Min(n => n.Y - n.Height / 2)) / drawn.View.Zoom;
        return IsOver(width, height) ? true
            : IsOver(width + ExtraWidth, height + ExtraHeight) ? null
            : false;

        bool IsOver(double w, double h) =>
            Math.Max(w, h) * scale > LongestSide || w * scale * h * scale > MostPixels;
    }
}
