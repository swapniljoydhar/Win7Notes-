using System.Drawing;

namespace Win7Note
{
    // Interface for controls that need to receive theme palette updates.
    // Replaces the reflection-based injection in FloatingBar.ApplyPalette.
    public interface IPaletteTarget
    {
        void ApplyPalette(NotePalette palette);
    }
}