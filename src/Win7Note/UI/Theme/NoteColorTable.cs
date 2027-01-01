using System;
using System.Drawing;
using System.Windows.Forms;

namespace Win7Note
{
    public sealed class NoteColorTable : ProfessionalColorTable
    {
        readonly NotePalette palette;
        public NoteColorTable(NotePalette palette) { this.palette = palette; }

        public override Color MenuStripGradientBegin { get { return palette.Panel; } }
        public override Color MenuStripGradientEnd { get { return palette.Panel; } }
        public override Color ToolStripDropDownBackground { get { return palette.Panel; } }
        public override Color MenuItemSelected { get { return palette.Hover; } }
        public override Color MenuItemBorder { get { return palette.Border; } }
        public override Color MenuBorder { get { return palette.Border; } }
        public override Color MenuItemSelectedGradientBegin { get { return palette.Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return palette.Hover; } }
        public override Color MenuItemPressedGradientBegin { get { return palette.Selected; } }
        public override Color MenuItemPressedGradientEnd { get { return palette.Selected; } }
        public override Color ToolStripGradientBegin { get { return palette.Panel; } }
        public override Color ToolStripGradientMiddle { get { return palette.Panel; } }
        public override Color ToolStripGradientEnd { get { return palette.Panel; } }
        public override Color StatusStripGradientBegin { get { return palette.Panel; } }
        public override Color StatusStripGradientEnd { get { return palette.Panel; } }
        public override Color SeparatorDark { get { return palette.Border; } }
        public override Color SeparatorLight { get { return palette.Panel; } }
        public override Color ImageMarginGradientBegin { get { return palette.Panel; } }
        public override Color ImageMarginGradientMiddle { get { return palette.Panel; } }
        public override Color ImageMarginGradientEnd { get { return palette.Panel; } }
        // Flat toolbar buttons: solid hover/pressed fills with a hairline border.
        public override Color ButtonSelectedHighlight { get { return palette.Hover; } }
        public override Color ButtonSelectedHighlightBorder { get { return palette.Border; } }
        public override Color ButtonPressedHighlight { get { return palette.Selected; } }
        public override Color ButtonPressedHighlightBorder { get { return palette.Border; } }
        public override Color ButtonCheckedHighlight { get { return palette.Selected; } }
        public override Color ButtonCheckedHighlightBorder { get { return palette.Border; } }
    }
}
