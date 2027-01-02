using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Win7Note
{
    // Privacy-blur overlay: screenshots the owner window, heavily downscales
    // and re-upscales it so no words remain readable, shades it and shows it
    // over the form. Presentation-only — the owner keeps the key handling
    // (H / Esc / Ctrl+Shift+H) and restores editor focus via Deactivated.
    // The overlay panel lives in the owner's Controls, so it is disposed
    // with the form; the controller owns the snapshot bitmap.
    public sealed class PrivacyBlurController : IDisposable
    {
        readonly Form owner;
        readonly Panel overlay;
        readonly Label message;
        Bitmap snapshot;
        bool active;
        NotePalette palette;

        // Raised when the overlay goes away; the owner refocuses the editor.
        public event Action Deactivated;

        public bool IsActive { get { return active; } }

        public PrivacyBlurController(Form owner, NotePalette palette)
        {
            this.owner = owner;
            this.palette = palette;
            overlay = new Panel
            {
                Visible = false,
                Location = new Point(0, 0),
                Size = owner.ClientSize,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                TabStop = false
            };
            message = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent,
                Text = "Privacy blur is on\n\nPress H or Esc to return",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold)
            };
            overlay.Controls.Add(message);
            owner.Controls.Add(overlay);
            overlay.BringToFront();
        }

        // Called from the owner's ApplyTheme so the overlay follows the palette.
        public void ApplyPalette(NotePalette value)
        {
            palette = value;
            overlay.BackColor = palette.Panel;
            message.ForeColor = palette.Text;
        }

        public void Toggle() { Set(!active); }

        public void Set(bool on)
        {
            if (on == active) return;
            active = on;
            if (on)
            {
                Capture();
                overlay.Bounds = owner.ClientRectangle;
                overlay.Visible = true;
                overlay.BringToFront();
                message.ForeColor = (palette != null) ? palette.Text : Color.Black;
            }
            else
            {
                overlay.Visible = false;
                overlay.BackgroundImage = null;
                if (snapshot != null)
                {
                    snapshot.Dispose();
                    snapshot = null;
                }
                Action handler = Deactivated;
                if (handler != null) handler();
            }
        }

        // Takes a screenshot of the window area, heavily downscales and
        // re-upscales it so no words remain readable, then shades it and
        // shows that as the overlay background.
        void Capture()
        {
            bool isDark = (palette != null) && palette.Dark;
            int alpha = isDark ? 150 : 130;
            Color panelColor = (palette != null) ? palette.Panel : Color.FromArgb(245, 245, 245);
            Color shade = isDark ? Color.FromArgb(18, 19, 23) : panelColor;

            try
            {
                Rectangle bounds = owner.Bounds;
                if (!owner.Visible || bounds.Width < 8 || bounds.Height < 8) { overlay.BackgroundImage = null; return; }
                using (var screen = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb))
                {
                    using (Graphics graphics = Graphics.FromImage(screen))
                        graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
                    int smallWidth = Math.Max(1, bounds.Width / 30);
                    int smallHeight = Math.Max(1, bounds.Height / 30);
                    using (var tiny = new Bitmap(smallWidth, smallHeight, PixelFormat.Format32bppArgb))
                    {
                        using (Graphics small = Graphics.FromImage(tiny))
                        {
                            small.InterpolationMode = InterpolationMode.Bilinear;
                            small.PixelOffsetMode = PixelOffsetMode.Half;
                            small.DrawImage(screen, new Rectangle(0, 0, smallWidth, smallHeight), 0, 0, bounds.Width, bounds.Height, GraphicsUnit.Pixel);
                        }
                        var blurred = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
                        using (Graphics large = Graphics.FromImage(blurred))
                        {
                            large.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            large.PixelOffsetMode = PixelOffsetMode.Half;
                            large.DrawImage(tiny, new Rectangle(0, 0, bounds.Width, bounds.Height), 0, 0, smallWidth, smallHeight, GraphicsUnit.Pixel);
                            using (var brush = new SolidBrush(Color.FromArgb(alpha, shade))) large.FillRectangle(brush, 0, 0, bounds.Width, bounds.Height);
                        }
                        if (snapshot != null) snapshot.Dispose();
                        snapshot = blurred;
                        overlay.BackgroundImage = snapshot;
                        overlay.BackgroundImageLayout = ImageLayout.Stretch;
                        overlay.BackColor = isDark ? Color.FromArgb(24, 24, 24) : panelColor;
                    }
                }
            }
            catch
            {
                overlay.BackgroundImage = null;
                overlay.BackColor = isDark ? Color.FromArgb(24, 24, 24) : panelColor;
            }
        }

        public void Dispose()
        {
            if (snapshot != null) { snapshot.Dispose(); snapshot = null; }
        }
    }
}