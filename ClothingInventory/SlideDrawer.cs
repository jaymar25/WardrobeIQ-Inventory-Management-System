namespace ClothingInventory
{
    public sealed class SlideDrawer
    {
        private readonly Control _host, _inner, _content;
        private readonly Panel _clip = new();
        private readonly int _drawerW, _top, _margin;
        private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
        private double _progress;              
        private bool _opening;
        public event Action? Moved; 

        public SlideDrawer(Control host, Control inner, Control content,
                           int drawerWidth, int top, int margin = 24)
        {
            _host = host; _inner = inner; _content = content;
            _drawerW = drawerWidth; _top = top; _margin = margin;

            _content.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            _clip.BackColor = inner.BackColor;
            _clip.Visible = false;
            _clip.Controls.Add(_inner);
            _host.Controls.Add(_clip);
            _clip.BringToFront();

            _timer.Tick += (s, e) =>
            {
                _progress += _opening ? 0.12 : -0.12;
                if (_progress >= 1) { _progress = 1; _timer.Stop(); }
                if (_progress <= 0) { _progress = 0; _timer.Stop(); }
                Layout();
            };
            _host.Resize += (s, e) => Layout();
            Layout();
        }

        public void Open() { _opening = true; _timer.Start(); }
        public void Close() { _opening = false; _timer.Start(); }

        private void Layout()
        {
            double eased = 1 - Math.Pow(1 - _progress, 3);         
            int visible = (int)Math.Round(_drawerW * eased);
            int h = Math.Max(0, _host.ClientSize.Height - _top);

            _clip.Visible = visible > 0;
            _clip.SetBounds(_host.ClientSize.Width - visible, _top, visible, h);
            _inner.SetBounds(visible - _drawerW, 0, _drawerW, h);

            int right = _host.ClientSize.Width - _margin - visible;
            _content.Width = Math.Max(200, right - _content.Left);
            Moved?.Invoke();
        }
    }
}