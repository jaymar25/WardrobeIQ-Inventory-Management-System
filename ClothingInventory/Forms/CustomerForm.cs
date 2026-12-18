using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Forms
{
    public partial class CustomerForm : Form
    {
        private const int PageMargin = 24;
        private const int TopBarH = 72;                   
        private const int ChipsY = TopBarH + 16;          
        private const int StatusY = ChipsY + 36 + 4;      
        private const int ListTopY = StatusY + 22 + 8;
        private sealed class ProductFlow : FlowLayoutPanel
        {
            public ProductFlow()
            {
                SetStyle(ControlStyles.Selectable, true);
                TabStop = true;
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                Focus();
                base.OnMouseDown(e);
            }
        }

        private sealed class CartLine
        {
            public Product Product = null!;
            public int Qty;
            public bool Selected = true;
        }

        private readonly ProductService _productService = new ProductService();
        private readonly InventoryService _inventoryService = new InventoryService();
        private readonly SalesService _salesService = new SalesService();

        private readonly List<CartLine> _cart = new();
        private readonly List<Button> _chips = new();
        private string? _category;

        private readonly System.Windows.Forms.Timer _searchTimer = new() { Interval = 250 };
        private FormWindowState _lastState = FormWindowState.Normal;
        public bool LoggedOut { get; private set; }
        private Font _small = null!;
        private Control _searchHost = null!;
        private readonly SearchSuggestBox _suggest = new();
        private List<Product> _allProducts = new();
        private bool _picking;

        private readonly Panel pnlTop = new() { Name = "pnlTop" };
        private readonly Panel logoBox = new() { Name = "logoBox" };
        private readonly CartButton btnCart = new() { Name = "btnCart", AccessibleName = "Cart", Size = new Size(56, 48) };
        private readonly Button btnLogout = new() { Name = "btnLogout", Text = "Log out", Size = new Size(120, 40) };

        private readonly FlowLayoutPanel flowChips = new() { Name = "flowChips" };
        private readonly ProductFlow flowProducts = new() { Name = "flowProducts" };

        public CustomerForm()
        {
            InitializeComponent();

            Text = "Customer";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1400, 800);
            Theme.Apply(this);
            _small = new Font(Theme.BodyMedium.FontFamily, 9f);

            foreach (Control old in new Control[]
            {
                lstResults, grpDetails, lblName, lblSize, lblColor, lblLocation, lblPrice, lblStock,
                nudQuantity, btnConfirm, btnCancel
            })
                Controls.Remove(old);

            pnlTop.Dock = DockStyle.Top;
            pnlTop.Height = TopBarH;
            pnlTop.BackColor = Theme.Surface;
            pnlTop.Paint += (s, e) =>
            {
                using var pen = new Pen(Theme.OutlineVariant);
                e.Graphics.DrawLine(pen, 0, pnlTop.Height - 1, pnlTop.Width, pnlTop.Height - 1);
            };
            
            pnlTop.Controls.Add(logoBox);
            pnlTop.Controls.Add(txtSearch);
            pnlTop.Controls.Add(btnSearch);
            pnlTop.Controls.Add(btnCart);
            pnlTop.Controls.Add(btnLogout);
            Controls.Add(pnlTop);

            var brandFont = new Font("Segoe UI Semibold", 16F);
            const int iconW = 52;                       
            logoBox.Size = new Size(iconW + TextRenderer.MeasureText("WardrobeIQ", brandFont).Width + 8, 40);
            logoBox.BackColor = Theme.Surface;
            logoBox.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                using (var pen = new Pen(Theme.OnSurface, 2.8f))
                {
                    pen.StartCap = pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;

                    g.DrawArc(pen, 17, 5, 10, 10, 180, 270);        
                    g.DrawLine(pen, 22, 15, 22, 18);                
                    g.DrawPolygon(pen, new[]                        
                    {
            new Point(22, 18), new Point(42, 32), new Point(2, 32)
        });
                }

                TextRenderer.DrawText(g, "WardrobeIQ", brandFont,
                    new Rectangle(iconW, 0, logoBox.Width - iconW, logoBox.Height),
                    Theme.OnSurface, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };

            txtSearch.PlaceholderText = "Search products";
            txtSearch.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _searchHost = Theme.OutlineInput(txtSearch);
            _searchHost.Paint += (s, e) =>
            {
                using var pen = new Pen(Theme.OutlineVariant);
                int lineX = _searchHost.Width - 48;
                e.Graphics.DrawLine(pen, lineX, 8, lineX, _searchHost.Height - 9);
            };
            btnSearch.Text = "Search";
            btnSearch.AccessibleName = "Search";
            btnSearch.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            Theme.StyleButton(btnSearch, M3Button.Icon, "\uE721");
            Theme.StyleButton(btnLogout, M3Button.Outlined, "\uE7E8");
            btnLogout.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            btnLogout.Click += (s, e) =>
            {
                if (!Theme.Confirm(this, "Log out", "Log out of your account?", "Log out")) return;
                LoggedOut = true;
                Close();
            };

            btnCart.Anchor = AnchorStyles.Top | AnchorStyles.Left;

            flowChips.WrapContents = false;
            flowChips.AutoScroll = false;
            flowChips.BackColor = Theme.Surface;
            Controls.Add(flowChips);
            BuildChips();

            lblStatus.AutoSize = false;
            lblStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;

            flowProducts.AutoScroll = true;
            flowProducts.WrapContents = true;
            flowProducts.FlowDirection = FlowDirection.LeftToRight;
            flowProducts.BackColor = Theme.Surface;
            Controls.Add(flowProducts);

            AcceptButton = btnSearch;
            btnSearch.Click += (s, e) => PickSuggestion(_suggest.Visible ? _suggest.SelectedText : txtSearch.Text);
            txtSearch.TextChanged += (s, e) =>
            {
                if (_picking) return;
                _searchTimer.Stop();
                _searchTimer.Start();
                UpdateSuggestions();
            };
            _searchTimer.Tick += (s, e) => { _searchTimer.Stop(); RunSearch(); };
            btnCart.Click += (s, e) => ShowCart();

            txtSearch.Enter += (s, e) => _allProducts = _productService.GetAll();
            txtSearch.LostFocus += (s, e) => _suggest.Hide();
            txtSearch.KeyDown += (s, e) =>
            {
                if (!_suggest.Visible) return;
                if (e.KeyCode == Keys.Down) _suggest.MoveSelection(1);
                else if (e.KeyCode == Keys.Up) _suggest.MoveSelection(-1);
                else if (e.KeyCode == Keys.Escape) _suggest.Hide();
                else return;
                e.Handled = e.SuppressKeyPress = true;
            };

            foreach (var c in new Control[] { this, pnlTop, logoBox, lblStatus, flowChips })
                c.MouseDown += (s, e) => _suggest.Hide();

            Resize += (s, e) =>
            {
                var state = WindowState;
                if (state == FormWindowState.Minimized)
                {
                    _lastState = state;            
                    return;
                }

                PlaceLayout();

                if (state != _lastState)
                {
                    _lastState = state;
                    if (IsHandleCreated)
                        BeginInvoke(new Action(() => { PlaceLayout(); RunSearch(); flowProducts.Invalidate(true); }));
                }
            };

            Theme.Finish(this);
            Controls.Add(_suggest);
            _suggest.Picked += PickSuggestion;
            PlaceLayout();
            Shown += (s, e) => { RunSearch(); flowProducts.Focus(); };
        }

        private void PlaceLayout()
        {
            if (WindowState == FormWindowState.Minimized) return;
            _suggest.Hide();

            int w = ClientSize.Width, h = ClientSize.Height;
            logoBox.Location = new Point(64, (TopBarH - logoBox.Height) / 2);
            int barW = Math.Max(300, Math.Min(640, w - 2 * 260));
            int sx = (w - barW) / 2;
            var target = new Rectangle(sx, (TopBarH - 40) / 2, barW, 40);
            if (_searchHost.Bounds != target)
            {
                _searchHost.Bounds = target;
                txtSearch.Width = barW - 12 - 52;           
                btnSearch.SetBounds(sx + barW - 44, target.Y + 2, 36, 36);
                btnSearch.BringToFront();
            }
            btnCart.Location = new Point(sx + barW + 12, (TopBarH - btnCart.Height) / 2);
            btnLogout.Location = new Point(w - PageMargin - btnLogout.Width, (TopBarH - btnLogout.Height) / 2);
           
            flowChips.SetBounds(PageMargin, ChipsY, Math.Max(200, w - 2 * PageMargin), 36);
            lblStatus.SetBounds(PageMargin, StatusY, 400, 22);
            flowProducts.SetBounds(PageMargin, ListTopY,
                Math.Max(240, w - 2 * PageMargin), Math.Max(100, h - ListTopY - PageMargin));
        }

        private void BuildChips()
        {
            var names = new List<string> { "All" };
            foreach (object? c in Options.Categories)
            {
                string name = c?.ToString() ?? "";
                if (name != "" && !names.Contains(name)) names.Add(name);
            }

            foreach (var name in names)
            {
                var chip = new Button
                {
                    Name = "chip" + name,
                    Text = name,
                    Margin = new Padding(0, 0, 8, 0),
                    Width = TextRenderer.MeasureText(name, Theme.LabelLarge).Width + 56
                };
                flowChips.Controls.Add(chip);
                Theme.StyleFilterChip(chip, name, "");
                Theme.SetChipChecked(chip, name == "All");

                string? value = name == "All" ? null : name;
                chip.Click += (s, e) =>
                {
                    _category = value;
                    foreach (var other in _chips) Theme.SetChipChecked(other, other == chip);
                    RunSearch();
                };
                _chips.Add(chip);
            }
        }

        private void UpdateSuggestions()
        {
            string typed = txtSearch.Text.Trim();
            if (typed == "" || !txtSearch.Focused) { _suggest.Hide(); return; }

            var matches = _allProducts
                .Where(p => _category == null || string.Equals(p.Category, _category, StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Name)
                .Where(n => n.Contains(typed, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(n => n.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
                .ThenBy(n => n)
                .Take(6)
                .ToList();

            _suggest.ShowSuggestions(typed, matches,
                pnlTop.Left + _searchHost.Left, pnlTop.Top + _searchHost.Bottom + 4, _searchHost.Width);
        }

        private void PickSuggestion(string text)
        {
            _searchTimer.Stop();
            _picking = true;                      
            txtSearch.Text = text;
            txtSearch.SelectionStart = text.Length;
            _picking = false;
            _suggest.Hide();
            RunSearch();
        }
        private void RunSearch()
        {
            string name = txtSearch.Text.Trim();
            var items = name == "" ? _productService.GetAll() : _productService.SearchByName(name);

            if (_category != null)
                items = items.Where(p => string.Equals(p.Category, _category, StringComparison.OrdinalIgnoreCase)).ToList();

            ShowProducts(items);
            lblStatus.Text = items.Count == 1 ? "1 product" : $"{items.Count} products";
        }

        private void ShowProducts(List<Product> items)
        {
            flowProducts.SuspendLayout();

            var old = flowProducts.Controls.Cast<Control>().ToList();
            flowProducts.Controls.Clear();
            foreach (var c in old) c.Dispose();

            foreach (var p in items)
                flowProducts.Controls.Add(MakeCard(p));

            if (items.Count == 0)
            {
                flowProducts.Controls.Add(new Label
                {
                    Text = "No items found.",
                    AutoSize = true,
                    Font = Theme.BodyLarge,
                    ForeColor = Theme.OnSurfaceVariant,
                    Margin = new Padding(4, 12, 4, 4)
                });
            }

            flowProducts.ResumeLayout();
        }

        private Color StockColor(Product p) =>
            !_inventoryService.IsAvailable(p) ? Theme.Error
            : p.Quantity <= InventoryService.LowStockLevel ? Theme.Warning
            : Theme.Success;

        private Control MakeCard(Product p)
        {
            const int W = 200, H = 300, pad = 12;
            bool available = _inventoryService.IsAvailable(p);

            var card = new Panel
            {
                Width = W,
                Height = H,
                Margin = new Padding(0, 0, 16, 16),
                BackColor = Theme.Surface,
                Cursor = Cursors.Hand
            };
            card.Region = new Region(Theme.RoundedRect(new Rectangle(0, 0, W, H), 12));
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var path = Theme.RoundedRect(new Rectangle(0, 0, W - 1, H - 1), 12);
                using var pen = new Pen(Theme.OutlineVariant);
                e.Graphics.DrawPath(pen, path);
            };

            var photo = new PhotoBox { Bounds = new Rectangle(pad, pad, W - 2 * pad, W - 2 * pad) };
            if (string.IsNullOrEmpty(p.ImagePath)) photo.ShowPlaceholder(p.Name);
            else photo.ShowStored(p.ImagePath, p.Name);

            var name = new Label
            {
                Text = p.Name,
                AutoSize = false,
                AutoEllipsis = true,
                Font = Theme.BodyLarge,
                ForeColor = available ? Theme.OnSurface : Theme.OnSurfaceVariant,
                Bounds = new Rectangle(pad, 196, W - 2 * pad, 24)
            };

            var meta = new Label
            {
                Text = $"Size {p.Size} \u00B7 {p.Color}",
                AutoSize = false,
                AutoEllipsis = true,
                Font = _small,
                ForeColor = Theme.OnSurfaceVariant,
                Bounds = new Rectangle(pad, 222, W - 2 * pad, 20)
            };

            var price = new Label
            {
                Text = $"{p.Price:C}",
                AutoSize = false,
                Font = Theme.TitleMedium,
                ForeColor = Theme.OnSurface,
                Bounds = new Rectangle(pad, 254, 100, 28)
            };

            Label Chip(string text, Color back, Color fore)
            {
                int cw = TextRenderer.MeasureText(text, Theme.LabelMedium).Width + 20;
                var l = new Label
                {
                    Text = text,
                    AutoSize = false,
                    Font = Theme.LabelMedium,
                    BackColor = back,
                    ForeColor = fore,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Bounds = new Rectangle(W - pad - cw, 256, cw, 24)
                };
                l.Region = new Region(Theme.RoundedRect(new Rectangle(0, 0, cw, 24), 8));
                return l;
            }

            Control status;
            if (!available)
                status = Chip("Sold out", Theme.ErrorContainer, Theme.OnErrorContainer);
            else if (p.Quantity <= InventoryService.LowStockLevel)
                status = Chip($"{p.Quantity} left", Theme.WarningContainer, Theme.OnWarningContainer);
            else
                status = new Label
                {
                    Text = "In stock",
                    AutoSize = false,
                    Font = _small,
                    ForeColor = Theme.Success,
                    TextAlign = ContentAlignment.MiddleRight,
                    Bounds = new Rectangle(W - pad - 80, 256, 80, 24)
                };

            card.Controls.AddRange(new Control[] { photo, name, meta, price, status });

            foreach (var c in new Control[] { card, photo, name, meta, price, status })
            {
                c.Cursor = Cursors.Hand;
                c.Click += (s, e) => { flowProducts.Focus(); ShowItemDialog(p); };
            }
            return card;
        }

        private void ShowItemDialog(Product p)
        {
            const int pad = 28, dlgW = 760, photoSize = 260, gap = 12;

            static string S(Product x) => x.Size?.ToString() ?? "";
            static string C(Product x) => x.Color?.ToString() ?? "";
            static List<string> ToList(System.Collections.IEnumerable src)
            {
                var list = new List<string>();
                foreach (object? o in src)
                {
                    string s = o?.ToString()?.Trim() ?? "";
                    if (s != "" && !list.Contains(s, StringComparer.OrdinalIgnoreCase)) list.Add(s);
                }
                return list;
            }

            var variants = _productService.GetAll()
                .Where(v => string.Equals(v.Name, p.Name, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (!variants.Any(v => v.Id == p.Id)) variants.Add(p);
            var allSizes = ToList(Options.Sizes);
            foreach (var v in variants)
                if (!allSizes.Contains(S(v), StringComparer.OrdinalIgnoreCase)) allSizes.Add(S(v));

            var allColors = ToList(Options.Colors);
            foreach (var v in variants)
                if (!allColors.Contains(C(v), StringComparer.OrdinalIgnoreCase)) allColors.Add(C(v));
            Product? sel = p;
            Product chosen = p;                      
            string? after = null;
            ReceiptLine? receipt = null;
            int addedQty = 0;

            using var dlg = new Form
            {
                Text = p.Name,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                AutoScaleMode = AutoScaleMode.None,
                BackColor = Theme.Surface,
                ForeColor = Theme.OnSurface,
                Font = Theme.BodyMedium,
                KeyPreview = true,
                ClientSize = new Size(dlgW, 360)
            };
            dlg.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) dlg.DialogResult = DialogResult.Cancel; };
            int x0 = pad + photoSize + pad;
            int w = dlgW - x0 - pad;
            int fieldW = (w - 2 * gap) / 3;          

            var photo = new PhotoBox { Bounds = new Rectangle(pad, pad, photoSize, photoSize) };
            if (string.IsNullOrEmpty(p.ImagePath)) photo.ShowPlaceholder(p.Name);
            else photo.ShowStored(p.ImagePath, p.Name);

            var nameLbl = new Label
            {
                Text = p.Name,
                Font = Theme.TitleLarge,
                AutoSize = false,
                AutoEllipsis = true,
                Bounds = new Rectangle(x0, pad, w, 36)
            };
            var metaLbl = new Label
            {
                Font = _small,
                ForeColor = Theme.OnSurfaceVariant,
                AutoSize = false,
                Bounds = new Rectangle(x0, 72, w, 22)
            };
            var locLbl = new Label
            {
                Font = _small,
                ForeColor = Theme.OnSurfaceVariant,
                AutoSize = false,
                Bounds = new Rectangle(x0, 96, w, 20)
            };
            var priceLbl = new Label
            {
                Font = new Font("Segoe UI Semibold", 22F),
                AutoSize = false,
                Bounds = new Rectangle(x0, 126, w, 44)
            };
            var stockLbl = new Label
            {
                Font = Theme.LabelLarge,
                AutoSize = false,
                Bounds = new Rectangle(x0, 174, w, 24)
            };

            var nud = new NumericUpDown { Minimum = 1, Maximum = Math.Max(1, p.Quantity), Value = 1 };
            var cmbSize = new FlatCombo { Name = "cmbDlgSize" };
            var cmbColor = new FlatCombo { Name = "cmbDlgColor" };

            cmbSize.Items.AddRange(allSizes.Cast<object>().ToArray());
            cmbColor.Items.AddRange(allColors.Cast<object>().ToArray());

            dlg.Controls.AddRange(new Control[] { photo, nameLbl, metaLbl, locLbl, priceLbl, stockLbl });
            int y1 = 210;
            int nextY = Theme.Field(dlg, "Quantity", nud, x0, y1, fieldW);
            Theme.Field(dlg, "Size", cmbSize, x0 + fieldW + gap, y1, fieldW);
            Theme.Field(dlg, "Color", cmbColor, x0 + 2 * (fieldW + gap), y1, fieldW);

            foreach (var cmb in new[] { cmbSize, cmbColor })
            {
                var host = cmb.Parent!;
                const int padX = 8;
                cmb.BackColor = nud.Parent!.BackColor;
                cmb.ForeColor = Theme.OnSurface;
                cmb.Font = nud.Font;
                cmb.Width = host.Width - 2 * padX;
                cmb.Location = new Point(padX, (host.Height - cmb.Height) / 2);
            }

            int rowBY = nextY + 16;
            int halfW = (w - gap) / 2;
            var btnAdd = new Button { Name = "btnDlgAdd", Text = "Add to cart" };
            btnAdd.SetBounds(x0, rowBY, halfW, 44);
            var btnBuy = new Button { Name = "btnDlgBuy", Text = "Buy now" };
            btnBuy.SetBounds(x0 + halfW + gap, rowBY, halfW, 44);
            dlg.Controls.AddRange(new Control[] { btnAdd, btnBuy });

            Theme.StyleButton(btnAdd, M3Button.Filled, "\uE7BF");
            Theme.StyleButton(btnBuy, M3Button.Tonal, "\uE73E");

            dlg.ClientSize = new Size(dlgW, rowBY + 44 + pad);
            void ApplyVariant()
            {
                string size = cmbSize.SelectedItem?.ToString() ?? "";
                string color = cmbColor.SelectedItem?.ToString() ?? "";
                sel = variants.FirstOrDefault(v =>
                    string.Equals(S(v), size, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(C(v), color, StringComparison.OrdinalIgnoreCase));

                metaLbl.Text = $"{p.Category} \u00B7 Size {size} \u00B7 {color}";

                if (sel == null)
                {
                    locLbl.Text = "";
                    priceLbl.Text = $"{p.Price:C}";
                    stockLbl.Text = "Not available in this size/color";
                    stockLbl.ForeColor = Theme.Error;
                    nud.Enabled = false;
                    btnAdd.Enabled = false;
                    btnBuy.Enabled = false;
                    return;
                }

                bool ok = _inventoryService.IsAvailable(sel);
                locLbl.Text = $"Find it in: {sel.Location}";
                priceLbl.Text = $"{sel.Price:C}";
                stockLbl.Text = _inventoryService.GetStockStatus(sel);
                stockLbl.ForeColor = StockColor(sel);

                nud.Maximum = Math.Max(1, sel.Quantity);
                if (nud.Value > nud.Maximum) nud.Value = nud.Maximum;
                nud.Enabled = ok;
                btnAdd.Enabled = ok;
                btnBuy.Enabled = ok;

                if (string.IsNullOrEmpty(sel.ImagePath)) photo.ShowPlaceholder(sel.Name);
                else photo.ShowStored(sel.ImagePath, sel.Name);
            }

            int si = cmbSize.FindStringExact(S(p));
            cmbSize.SelectedIndex = si >= 0 ? si : 0;
            int ci = cmbColor.FindStringExact(C(p));
            cmbColor.SelectedIndex = ci >= 0 ? ci : 0;
            ApplyVariant();

            cmbSize.SelectedIndexChanged += (s, e) => ApplyVariant();
            cmbColor.SelectedIndexChanged += (s, e) => ApplyVariant();
            btnAdd.Click += (s, e) =>
            {
                if (sel == null) return;
                if (TryAddToCart(sel, (int)nud.Value, out string msg))
                {
                    chosen = sel;
                    addedQty = (int)nud.Value;
                    dlg.DialogResult = DialogResult.OK;
                }
                else Theme.Snack(dlg, msg, true);
            };

            btnBuy.Click += (s, e) =>
            {
                if (sel == null) return;
                int qty = (int)nud.Value;
                bool yes = Theme.Confirm(dlg, "Confirm purchase",
                    $"Buy {qty} x {sel.Name} ({sel.Size}, {sel.Color}) for {sel.Price * qty:C}?", "Buy");
                if (!yes) return;

                var result = _salesService.RecordSale(sel, qty);
                if (result.Success)
                {
                    receipt = ToReceipt(sel, qty);    
                    after = result.Message;
                    dlg.DialogResult = DialogResult.OK;
                }
                else Theme.Snack(dlg, result.Message, true);
            };

            dlg.ShowDialog(this);

            BeginInvoke(new Action(() =>
            {
                RunSearch();
                UpdateCartButton();
                if (addedQty > 0)
                {
                    if (ShowAddedDialog(chosen, addedQty)) ShowCart();
                }
                else if (receipt != null)
                    ShowReceipt(this, new List<ReceiptLine> { receipt });
                else if (after != null)
                    Theme.Snack(this, after);
            }));
        }

        private sealed record ReceiptLine(string Name, string Size, string Color, int Qty, decimal Price);

        private static ReceiptLine ToReceipt(Product p, int qty) =>
            new(p.Name, p.Size?.ToString() ?? "", p.Color?.ToString() ?? "", qty, p.Price);

        private void ShowReceipt(IWin32Window owner, List<ReceiptLine> lines)
        {
            if (lines.Count == 0) return;

            const int pad = 28, dlgW = 760, rowH = 44, maxRows = 6;
            int tableW = dlgW - 2 * pad;
            int[] colX = { 16, 290, 440, 496, 600 };
            int[] colW = { 264, 140, 50, 98, 80 };
            string[] heads = { "Item", "Details", "Qty", "Price", "Total" };

            string orderNo = $"{DateTime.Now:yyMMdd}-{Random.Shared.Next(1000, 10000)}";
            decimal grand = lines.Sum(l => l.Price * l.Qty);

            using var dlg = new Form
            {
                Text = "Receipt",
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                AutoScaleMode = AutoScaleMode.None,
                BackColor = Theme.Surface,
                ForeColor = Theme.OnSurface,
                Font = Theme.BodyMedium,
                ClientSize = new Size(dlgW, 500)
            };

            var title = new Label
            {
                Text = "Thank you for your purchase!",
                Font = Theme.TitleLarge,
                AutoSize = false,
                Bounds = new Rectangle(pad, pad, tableW, 36)
            };
            var orderLbl = new Label
            {
                Text = $"Order {orderNo}   \u00B7   {DateTime.Now:d MMM yyyy, HH:mm}",
                Font = _small,
                ForeColor = Theme.OnSurfaceVariant,
                AutoSize = false,
                Bounds = new Rectangle(pad, pad + 40, tableW, 22)
            };

            Label Cell(string text, int col, Font font, Color fore) => new Label
            {
                Text = text,
                Font = font,
                ForeColor = fore,
                AutoSize = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Bounds = new Rectangle(colX[col], 0, colW[col], rowH)
            };

            int headY = pad + 80;
            var head = new Panel
            {
                BackColor = Theme.SurfaceContainerLow,
                Bounds = new Rectangle(pad, headY, tableW, rowH)
            };
            var headFont = new Font(Theme.BodyMedium, FontStyle.Bold);
            for (int i = 0; i < heads.Length; i++)
                head.Controls.Add(Cell(heads[i], i, headFont, Theme.OnSurface));

            bool scroll = lines.Count > maxRows;
            int rowW = tableW - (scroll ? SystemInformation.VerticalScrollBarWidth : 0);
            int listH = rowH * Math.Min(lines.Count, maxRows);

            var list = new FlowLayoutPanel
            {
                Bounds = new Rectangle(pad, headY + rowH, tableW, listH),
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Theme.Surface
            };

            foreach (var l in lines)
            {
                var row = new Panel { Width = rowW, Height = rowH, Margin = new Padding(0), BackColor = Theme.Surface };
                row.Paint += (s, e) =>
                {
                    using var pen = new Pen(Theme.OutlineVariant);
                    e.Graphics.DrawLine(pen, 0, rowH - 1, row.Width, rowH - 1);
                };
                string details = string.Join(" \u00B7 ", new[] { l.Size, l.Color }.Where(x => x != ""));
                row.Controls.Add(Cell(l.Name, 0, _small, Theme.OnSurface));
                row.Controls.Add(Cell(details, 1, _small, Theme.OnSurface));
                row.Controls.Add(Cell(l.Qty.ToString(), 2, _small, Theme.OnSurface));
                row.Controls.Add(Cell($"{l.Price:C}", 3, _small, Theme.OnSurface));
                row.Controls.Add(Cell($"{l.Price * l.Qty:C}", 4, _small, Theme.OnSurface));
                list.Controls.Add(row);
            }

            int totalY = headY + rowH + listH + 20;
            var totalLbl = new Label
            {
                Text = $"Total   {grand:C}",
                Font = new Font("Segoe UI Semibold", 16F),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleRight,
                Bounds = new Rectangle(pad, totalY, tableW, 44)
            };

            int bottomY = totalY + 44 + 16;
            var note = new Label
            {
                Text = "Keep this order number if you need help with your purchase.",
                Font = _small,
                ForeColor = Theme.OnSurfaceVariant,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Bounds = new Rectangle(pad, bottomY, tableW - 160, 44)
            };
            var btnDone = new Button { Name = "btnReceiptDone", Text = "Done", DialogResult = DialogResult.OK };
            btnDone.SetBounds(dlgW - pad - 140, bottomY, 140, 44);

            dlg.Controls.AddRange(new Control[] { title, orderLbl, head, list, totalLbl, note, btnDone });
            Theme.StyleButton(btnDone, M3Button.Filled, "\uE73E");
            dlg.AcceptButton = btnDone;
            dlg.CancelButton = btnDone;
            dlg.ClientSize = new Size(dlgW, bottomY + 44 + pad);

            dlg.ShowDialog(owner);
        }

        private bool TryAddToCart(Product p, int qty, out string message)
        {
            var line = _cart.FirstOrDefault(l => l.Product.Id == p.Id);
            int already = line?.Qty ?? 0;

            if (already + qty > p.Quantity)
            {
                message = already == 0
                    ? $"Only {p.Quantity} in stock."
                    : $"You already have {already} in your cart. Only {p.Quantity} in stock.";
                return false;
            }

            if (line == null) _cart.Add(new CartLine { Product = p, Qty = qty });
            else { line.Qty += qty; line.Product = p; }

            UpdateCartButton();
            message = $"Added {qty} x {p.Name} to cart.";
            return true;
        }

        private bool ShowAddedDialog(Product p, int qty)
        {
            const int pad = 24, dlgW = 560;
            bool removed = false;

            using var dlg = new Form
            {
                Text = "WardrobeIQ",
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                AutoScaleMode = AutoScaleMode.None,
                BackColor = Theme.Surface,
                ForeColor = Theme.OnSurface,
                Font = Theme.BodyMedium,
                ClientSize = new Size(dlgW, 260)
            };

            var title = new Label
            {
                Text = "Added to your cart!",
                Font = Theme.TitleLarge,
                AutoSize = false,
                Bounds = new Rectangle(pad, pad, dlgW - 2 * pad, 32)
            };

            var row = new Panel
            {
                BackColor = Theme.SurfaceContainerLow,
                Bounds = new Rectangle(pad, 72, dlgW - 2 * pad, 100)
            };
            row.Region = new Region(Theme.RoundedRect(new Rectangle(0, 0, row.Width, row.Height), 12));

            var photo = new PhotoBox { Bounds = new Rectangle(14, 14, 72, 72) };
            if (string.IsNullOrEmpty(p.ImagePath)) photo.ShowPlaceholder(p.Name);
            else photo.ShowStored(p.ImagePath, p.Name);

            const int textX = 100, priceW = 130;
            int textW = row.Width - textX - priceW - 24;

            var nameLbl = new Label
            {
                Text = p.Name,
                Font = Theme.BodyLarge,
                AutoSize = false,
                AutoEllipsis = true,
                Bounds = new Rectangle(textX, 16, textW, 26)
            };
            var metaLbl = new Label
            {
                Text = $"Size {p.Size} \u00B7 {p.Color} \u00B7 Qty {qty}",
                Font = _small,
                ForeColor = Theme.OnSurfaceVariant,
                AutoSize = false,
                AutoEllipsis = true,
                Bounds = new Rectangle(textX, 46, textW, 20)
            };
            var priceLbl = new Label
            {
                Text = $"{p.Price * qty:C}",
                Font = Theme.TitleMedium,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleRight,
                Bounds = new Rectangle(row.Width - 14 - priceW, 14, priceW, 28)
            };
            var remove = new Label
            {
                Text = "Remove",
                Font = new Font(Theme.BodyMedium, FontStyle.Underline),
                ForeColor = Theme.Primary,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleRight,
                Cursor = Cursors.Hand,
                Bounds = new Rectangle(row.Width - 14 - priceW, 58, priceW, 22)
            };
            row.Controls.AddRange(new Control[] { photo, nameLbl, metaLbl, priceLbl, remove });

            int bw = (dlgW - 2 * pad - 12) / 2;
            var btnContinue = new Button { Name = "btnContinue", Text = "Continue shopping", DialogResult = DialogResult.Cancel };
            btnContinue.SetBounds(pad, 192, bw, 44);
            var btnView = new Button { Name = "btnViewCart", Text = $"View my cart ({_cart.Sum(l => l.Qty)})" };
            btnView.SetBounds(pad + bw + 12, 192, bw, 44);

            dlg.Controls.AddRange(new Control[] { title, row, btnContinue, btnView });
            Theme.StyleButton(btnContinue, M3Button.Outlined, "");
            Theme.StyleButton(btnView, M3Button.Filled, "\uE7BF");
            dlg.CancelButton = btnContinue;
            dlg.ClientSize = new Size(dlgW, 192 + 44 + pad);

            btnView.Click += (s, e) => dlg.DialogResult = DialogResult.Yes;
            remove.Click += (s, e) =>
            {
                RemoveFromCart(p, qty);
                removed = true;
                dlg.DialogResult = DialogResult.Cancel;
            };

            var result = dlg.ShowDialog(this);
            if (removed) Theme.Snack(this, $"Removed {p.Name} from your cart.");
            return result == DialogResult.Yes;
        }

        private void RemoveFromCart(Product p, int qty)
        {
            var line = _cart.FirstOrDefault(l => l.Product.Id == p.Id);
            if (line == null) return;

            line.Qty -= qty;
            if (line.Qty <= 0) _cart.Remove(line);
            UpdateCartButton();
        }

        private void UpdateCartButton()
        {
            btnCart.Count = _cart.Sum(l => l.Qty);
        }

        private void ShowCart()
        {
            const int dlgW = 980, dlgH = 580, pad = 24, listW = 640, sumX = pad + listW + 20, sumW = dlgW - sumX - pad;

            using var dlg = new Form
            {
                Text = "Shopping cart",
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                AutoScaleMode = AutoScaleMode.None,
                BackColor = Theme.Surface,
                ForeColor = Theme.OnSurface,
                Font = Theme.BodyMedium,
                ClientSize = new Size(dlgW, dlgH)
            };

            var title = new Label
            {
                Text = "Your shopping cart",
                AutoSize = false,
                Bounds = new Rectangle(pad, 20, 500, 36)
            };

            var list = new FlowLayoutPanel
            {
                Bounds = new Rectangle(pad, 68, listW, 410),
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Theme.Surface
            };
            typeof(Control).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(list, true);

            var chkAll = new CheckBox { Text = "All", Bounds = new Rectangle(pad + 4, 492, 100, 32) };
            var summary = new Panel
            {
                BackColor = Theme.SurfaceContainerLow,
                Bounds = new Rectangle(sumX, 68, sumW, 290)
            };
            summary.Region = new Region(Theme.RoundedRect(new Rectangle(0, 0, summary.Width, summary.Height), 12));

            var lblSumTitle = new Label { Text = "Order summary", AutoSize = false, Bounds = new Rectangle(20, 18, sumW - 40, 22) };
            var lblItems = new Label { AutoSize = false, Bounds = new Rectangle(20, 46, sumW - 40, 22) };
            var lblTotal = new Label { AutoSize = false, Bounds = new Rectangle(20, 74, sumW - 40, 44) };
            var btnPurchase = new Button { Name = "btnPurchase", Bounds = new Rectangle(20, 134, sumW - 40, 44) };
            var btnContinue = new Button { Name = "btnContinue", Text = "Continue shopping", Bounds = new Rectangle(20, 188, sumW - 40, 44) };
            var btnClear = new Button { Name = "btnClear", Text = "Clear cart", Bounds = new Rectangle(20, 240, sumW - 40, 36) };
            summary.Controls.AddRange(new Control[] { lblSumTitle, lblItems, lblTotal, btnPurchase, btnContinue, btnClear });

            dlg.Controls.AddRange(new Control[] { title, list, chkAll, summary });
            Theme.StyleControls(dlg);

            title.Font = Theme.TitleLarge;
            lblSumTitle.Font = Theme.BodyMedium;
            lblSumTitle.ForeColor = Theme.OnSurfaceVariant;
            lblItems.Font = Theme.BodyLarge;
            lblItems.ForeColor = Theme.OnSurfaceVariant;
            lblTotal.Font = new Font("Segoe UI Semibold", 22F);
            Theme.StyleButton(btnPurchase, M3Button.Filled, "\uE73E");
            Theme.StyleButton(btnContinue, M3Button.Outlined, "");
            Theme.StyleButton(btnClear, M3Button.Text, "\uE74D");
            dlg.CancelButton = btnContinue;

            bool updating = false;

            void UpdateTotals()
            {
                var sel = _cart.Where(l => l.Selected).ToList();
                int units = sel.Sum(l => l.Qty);
                decimal total = sel.Sum(l => l.Product.Price * l.Qty);

                lblItems.Text = units == 1 ? "1 item" : $"{units} items";
                lblTotal.Text = $"{total:C}";
                btnPurchase.Text = $"Purchase ({units})";
                btnPurchase.Enabled = units > 0;
                btnClear.Enabled = _cart.Count > 0;

                updating = true;
                chkAll.Checked = _cart.Count > 0 && _cart.All(l => l.Selected);
                updating = false;

                UpdateCartButton();
            }

            void Fill()
            {
                int scroll = -list.AutoScrollPosition.Y;
                list.SuspendLayout();

                var old = list.Controls.Cast<Control>().ToList();
                list.Controls.Clear();
                foreach (var c in old) c.Dispose();

                int rowW = listW - SystemInformation.VerticalScrollBarWidth - 8;
                foreach (var line in _cart)
                    list.Controls.Add(MakeCartRow(line, rowW, UpdateTotals, Fill));

                if (_cart.Count == 0)
                {
                    list.Controls.Add(new Label
                    {
                        Text = "Your cart is empty.",
                        AutoSize = true,
                        Font = Theme.BodyLarge,
                        ForeColor = Theme.OnSurfaceVariant,
                        Margin = new Padding(4, 12, 4, 4)
                    });
                }

                list.ResumeLayout();
                list.AutoScrollPosition = new Point(0, scroll);
                UpdateTotals();
            }

            chkAll.CheckedChanged += (s, e) =>
            {
                if (updating) return;
                foreach (var l in _cart) l.Selected = chkAll.Checked;
                foreach (Control row in list.Controls)
                    foreach (Control c in row.Controls)
                        if (c is CheckBox cb) cb.Checked = chkAll.Checked;
                UpdateTotals();
            };

            btnContinue.Click += (s, e) => dlg.Close();

            btnClear.Click += (s, e) =>
            {
                bool yes = Theme.Confirm(dlg, "Clear cart", "Remove all items from your cart?", "Clear");
                if (!yes) return;
                _cart.Clear();
                Fill();
            };

            btnPurchase.Click += (s, e) =>
            {
                var chosen = _cart.Where(l => l.Selected).ToList();
                if (chosen.Count == 0) return;
                var latest = _productService.GetAll().ToDictionary(p => p.Id);
                foreach (var line in chosen)
                    if (latest.TryGetValue(line.Product.Id, out var fresh))
                        line.Product = fresh;
                Fill();

                int units = chosen.Sum(l => l.Qty);
                decimal total = chosen.Sum(l => l.Product.Price * l.Qty);
                bool yes = Theme.Confirm(dlg, "Confirm purchase", $"Buy {units} item(s) for {total:C}?", "Buy");
                if (!yes) return;

                var failed = new List<string>();
                var bought = new List<ReceiptLine>();                      
                foreach (var line in chosen)
                {
                    var result = _salesService.RecordSale(line.Product, line.Qty);
                    if (result.Success)
                    {
                        bought.Add(ToReceipt(line.Product, line.Qty));    
                        _cart.Remove(line);
                    }
                    else failed.Add(result.Message);
                }
                Fill();

                ShowReceipt(dlg, bought);                               

                if (failed.Count > 0) Theme.Snack(dlg, failed[0], true);
                else if (_cart.Count == 0) dlg.DialogResult = DialogResult.OK;
                else Theme.Snack(dlg, "The rest are still in your cart.");
            };

            Fill();
            dlg.ShowDialog(this);
            RunSearch();
            UpdateCartButton();
        }

        private Control MakeCartRow(CartLine line, int width, Action onChanged, Action refill)
        {
            var p = line.Product;

            var row = new Panel
            {
                Width = width,
                Height = 92,
                Margin = new Padding(0),
                BackColor = Theme.Surface
            };
            row.Paint += (s, e) =>
            {
                using var pen = new Pen(Theme.OutlineVariant);
                e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
            };

            Button IconBtn(string glyph, string accessible, Rectangle bounds)
            {
                var b = new Button
                {
                    Text = glyph,
                    AccessibleName = accessible,
                    Bounds = bounds,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe MDL2 Assets", 11F),
                    BackColor = Theme.Surface,
                    ForeColor = Theme.OnSurface,
                    UseVisualStyleBackColor = false,
                    Cursor = Cursors.Hand,
                    TabStop = false
                };
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = Theme.SurfaceContainerLow;
                b.FlatAppearance.MouseDownBackColor = Theme.SurfaceContainerLow;
                return b;
            }

            int trashX = width - 40;
            int totalX = trashX - 8 - 110;
            int plusX = totalX - 16 - 32;
            int qtyX = plusX - 36;
            int minusX = qtyX - 32;
            int nameX = 120;
            int nameW = minusX - nameX - 12;

            var chk = new CheckBox { Checked = line.Selected, Bounds = new Rectangle(4, 30, 28, 32) };
            chk.CheckedChanged += (s, e) => { line.Selected = chk.Checked; onChanged(); };

            var photo = new PhotoBox { Bounds = new Rectangle(40, 12, 66, 66) };
            if (string.IsNullOrEmpty(p.ImagePath)) photo.ShowPlaceholder(p.Name);
            else photo.ShowStored(p.ImagePath, p.Name);

            var name = new Label
            {
                Text = p.Name,
                AutoSize = false,
                AutoEllipsis = true,
                Font = Theme.BodyLarge,
                Bounds = new Rectangle(nameX, 14, nameW, 26)
            };
            var meta = new Label
            {
                Text = $"Size {p.Size} \u00B7 {p.Color} \u00B7 {p.Price:C} each",
                AutoSize = false,
                AutoEllipsis = true,
                Font = _small,
                ForeColor = Theme.OnSurfaceVariant,
                Bounds = new Rectangle(nameX, 42, nameW, 20)
            };
            var avail = new Label
            {
                Text = $"Available: {p.Quantity}",
                AutoSize = false,
                Font = new Font(Theme.BodyMedium.FontFamily, 8.5f),
                ForeColor = Theme.Warning,
                Bounds = new Rectangle(nameX, 64, nameW, 18),
                Visible = false
            };

            var minus = IconBtn("\uE108", "Decrease", new Rectangle(minusX, 29, 32, 34));
            var qty = new Label
            {
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Theme.BodyLarge,
                Bounds = new Rectangle(qtyX, 29, 36, 34)
            };
            var plus = IconBtn("\uE109", "Increase", new Rectangle(plusX, 29, 32, 34));

            var total = new Label
            {
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleRight,
                Font = Theme.TitleMedium,
                Bounds = new Rectangle(totalX, 29, 110, 34)
            };

            var remove = IconBtn("\uE74D", "Remove", new Rectangle(trashX, 29, 32, 34));
            remove.ForeColor = Theme.OnSurfaceVariant;
            void UpdateRow(bool notify)
            {
                qty.Text = line.Qty.ToString();
                total.Text = (p.Price * line.Qty).ToString("C");
                minus.Enabled = line.Qty > 1;
                plus.Enabled = line.Qty < p.Quantity;
                avail.Visible = line.Qty >= p.Quantity;
                if (notify) onChanged();
            }
            UpdateRow(false);

            minus.Click += (s, e) => { if (line.Qty > 1) { line.Qty--; UpdateRow(true); } };
            plus.Click += (s, e) => { if (line.Qty < p.Quantity) { line.Qty++; UpdateRow(true); } };
            remove.Click += (s, e) => { _cart.Remove(line); refill(); };

            row.Controls.AddRange(new Control[] { chk, photo, name, meta, avail, minus, qty, plus, total, remove });
            return row;
        }

        private sealed class CartButton : Button
        {
            private int _count;
            private bool _hot;

            [System.ComponentModel.Browsable(false)]
            [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
            public int Count
            {
                get => _count;
                set { _count = value; Invalidate(); }
            }

            public CartButton()
            {
                SetStyle(ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw, true);
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                Cursor = Cursors.Hand;
                TabStop = false;
            }



            protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(Parent?.BackColor ?? BackColor);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                if (_hot)
                {
                    using var hover = new SolidBrush(Theme.SurfaceContainerLow);
                    g.FillEllipse(hover, 2, 6, Height - 10, Height - 10);
                }
                float size = Height - 18;
                float s = size / 100f;
                var state = g.Save();
                g.TranslateTransform(6, 12);
                g.ScaleTransform(s, s);

                using (var pen = new Pen(Theme.OnSurface, 8f))
                {
                    pen.StartCap = pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;

                    g.DrawLines(pen, new[] { new PointF(6, 14), new PointF(20, 14), new PointF(34, 66), new PointF(86, 66) });
                    g.DrawLine(pen, 25, 32, 84, 32);      
                    g.DrawLine(pen, 31, 52, 74, 52);     
                    g.DrawLine(pen, 84, 32, 74, 52);      
                }
                using (var dark = new SolidBrush(Theme.OnSurface))
                {
                    g.FillEllipse(dark, 36, 76, 14, 14);  
                    g.FillEllipse(dark, 70, 76, 14, 14);
                }
                g.Restore(state);
                if (_count > 0)
                {
                    string text = _count > 99 ? "99+" : _count.ToString();
                    int d = text.Length > 2 ? 26 : text.Length == 2 ? 22 : 20;
                    var badge = new Rectangle(Width - d - 1, 1, d, 20);
                    using var red = new SolidBrush(Color.FromArgb(217, 56, 56));
                    using var path = new System.Drawing.Drawing2D.GraphicsPath();
                    path.AddArc(badge.X, badge.Y, 20, 20, 90, 180);
                    path.AddArc(badge.Right - 20, badge.Y, 20, 20, 270, 180);
                    path.CloseFigure();
                    g.FillPath(red, path);

                    using var f = new Font("Segoe UI Semibold", 8.5f);
                    TextRenderer.DrawText(g, text, f, badge, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }
        }
        private sealed class FlatCombo : ComboBox
        {
            public FlatCombo()
            {
                SetStyle(ControlStyles.UserPaint |
                         ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw, true);
                DropDownStyle = ComboBoxStyle.DropDownList;
                DrawMode = DrawMode.OwnerDrawFixed;
                FlatStyle = FlatStyle.Flat;
                ItemHeight = 24;
            }

            protected override void OnSelectedIndexChanged(EventArgs e) { Invalidate(); base.OnSelectedIndexChanged(e); }
            protected override void OnDropDownClosed(EventArgs e) { Invalidate(); base.OnDropDownClosed(e); }
            protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(BackColor);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                var fore = Enabled ? ForeColor : Theme.OnSurfaceVariant;
                var textRect = new Rectangle(2, 0, Width - 28, Height);
                TextRenderer.DrawText(g, Text, Font, textRect, fore,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

                int cx = Width - 14, cy = Height / 2;
                using var pen = new Pen(fore, 1.6f)
                {
                    StartCap = System.Drawing.Drawing2D.LineCap.Round,
                    EndCap = System.Drawing.Drawing2D.LineCap.Round
                };
                g.DrawLines(pen, new[] { new Point(cx - 4, cy - 2), new Point(cx, cy + 2), new Point(cx + 4, cy - 2) });
            }

            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool hot = (e.State & DrawItemState.Selected) != 0;
                using var back = new SolidBrush(hot ? Theme.SurfaceContainerLow : BackColor);
                e.Graphics.FillRectangle(back, e.Bounds);
                TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font,
                    new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 6, e.Bounds.Height),
                    ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}
