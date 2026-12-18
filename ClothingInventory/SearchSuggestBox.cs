using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Forms
{
    public sealed class SearchSuggestBox : Control
    {
        private const int RowH = 40, Pad = 8, Radius = 16;

        private readonly List<string> _items = new();     
        private string _typed = "";
        private int _selected;                             
        private int _hot = -1;                            

        private readonly Font _font = new(Theme.BodyLarge, FontStyle.Regular);
        private readonly Font _bold = new(Theme.BodyLarge, FontStyle.Bold);
        private readonly Font _icon = new("Segoe MDL2 Assets", 10F);

        private const TextFormatFlags Flags =
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
            TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;

        public event Action<string>? Picked;

        public string SelectedText =>
            _selected >= 0 && _selected < _items.Count ? _items[_selected] : _typed;

        public SearchSuggestBox()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Visible = false;
            Cursor = Cursors.Hand;
            BackColor = Color.White;
        }

        public void ShowSuggestions(string typed, IEnumerable<string> suggestions, int x, int y, int width)
        {
            _typed = typed;
            _items.Clear();
            _items.Add(typed);
            _items.AddRange(suggestions);
            _selected = 0;
            _hot = -1;

            SetBounds(x, y, width, _items.Count * RowH + 2 * Pad);
            Region?.Dispose();
            using (var path = Theme.RoundedRect(new Rectangle(0, 0, Width, Height), Radius))
                Region = new Region(path);

            Visible = true;
            BringToFront();
            Invalidate();
        }

        public void MoveSelection(int step)
        {
            if (_items.Count == 0) return;
            _selected = (_selected + step + _items.Count) % _items.Count;
            _hot = -1;
            Invalidate();
        }

        private int RowAt(int y)
        {
            if (y < Pad) return -1;
            int i = (y - Pad) / RowH;
            return i < _items.Count ? i : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = RowAt(e.Y);
            if (i != _hot) { _hot = i; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hot = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int i = RowAt(e.Y);
            if (e.Button == MouseButtons.Left && i >= 0) Picked?.Invoke(_items[i]);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Color.White);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            int active = _hot >= 0 ? _hot : _selected;

            for (int i = 0; i < _items.Count; i++)
            {
                int y = Pad + i * RowH;
                var back = i == active ? Theme.SurfaceContainerLow : Color.White;

                if (i == active)
                {
                    using var fill = new SolidBrush(back);
                    g.FillRectangle(fill, 0, y, Width, RowH);
                    using var bar = new SolidBrush(Theme.Primary);
                    g.FillRectangle(bar, 0, y, 4, RowH);
                }

                TextRenderer.DrawText(g, "\uE721", _icon, new Rectangle(18, y, 24, RowH),
                    Theme.OnSurfaceVariant, back, Flags);

                int x = 52;
                void Part(string text, Font font, Color color)
                {
                    int room = Width - 16 - x;
                    if (text == "" || room <= 0) return;
                    int w = TextRenderer.MeasureText(g, text, font, new Size(int.MaxValue, RowH),
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
                    TextRenderer.DrawText(g, text, font, new Rectangle(x, y, Math.Min(w, room), RowH),
                        color, back, Flags);
                    x += w;
                }

                string item = _items[i];
                if (i == 0)
                {
                    Part(item, _font, Theme.OnSurface);
                    Part("  - Search", _font, Theme.OnSurfaceVariant);
                    continue;
                }

                int at = item.IndexOf(_typed, StringComparison.OrdinalIgnoreCase);
                if (at < 0)
                {
                    Part(item, _bold, Theme.OnSurface);
                    continue;
                }
                Part(item.Substring(0, at), _bold, Theme.OnSurface);
                Part(item.Substring(at, _typed.Length), _font, Theme.OnSurface);
                Part(item.Substring(at + _typed.Length), _bold, Theme.OnSurface);
            }

            using var border = Theme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), Radius);
            using var pen = new Pen(Theme.OutlineVariant);
            g.DrawPath(pen, border);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _font.Dispose();
                _bold.Dispose();
                _icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}