using ClothingInventory.Forms;
using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Views
{
    public class SearchView : UserControl
    {
        private readonly ProductService _productService = new ProductService();

        private readonly TextBox txtSearch = new() { Name = "txtSearch", PlaceholderText = "Search by item name" };
        private readonly Button btnSearch = new() { Name = "btnSearch", Text = "Search", AccessibleName = "Search" };
        private readonly Button btnLowStock = new() { Name = "btnLowStock" };
        private readonly Label lblStatus = new() { Name = "lblStatus", AutoSize = false };
        private readonly DataGridView dgvResults = new() { Name = "dgvResults" };

        private readonly SearchSuggestBox _suggest = new();
        private readonly Control _searchHost;
        private List<Product> _allProducts = new();
        private bool _picking;

        private string _lastQuery = "";

        public SearchView()
        {
            Size = new Size(1112, 636);
            BackColor = Theme.Surface;
            Font = Theme.BodyMedium;

            Controls.AddRange(new Control[] { txtSearch, btnSearch, btnLowStock, lblStatus, dgvResults });
            Theme.StyleControls(this);

            const int margin = 24;
            const int barW = 480;
            int w = Width;

            _searchHost = Theme.OutlineInput(txtSearch);
            _searchHost.Bounds = new Rectangle(margin, 24, barW, 40);
            txtSearch.Width = barW - 12 - 52;                  
            _searchHost.Paint += (s, e) =>
            {
                using var pen = new Pen(Theme.OutlineVariant);
                int lineX = _searchHost.Width - 48;
                e.Graphics.DrawLine(pen, lineX, 8, lineX, _searchHost.Height - 9);
            };

            Theme.StyleButton(btnSearch, M3Button.Icon, "\uE721");
            btnSearch.SetBounds(margin + barW - 44, 26, 36, 36);
            btnSearch.BringToFront();
            Theme.StyleFilterChip(btnLowStock, "Low stock", "\uE7BA");
            btnLowStock.SetBounds(margin, 76, 130, 32);

            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            lblStatus.SetBounds(margin + 146, 76, w - 2 * margin - 146, 32);
            lblStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            dgvResults.SetBounds(margin, 120, w - 2 * margin, Height - 120 - margin);
            dgvResults.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvResults.ReadOnly = true;
            dgvResults.AllowUserToAddRows = false;
            dgvResults.MultiSelect = false;
            Theme.ShowStockChips(dgvResults, InventoryService.LowStockLevel);
            Photos.AddToGrid(dgvResults);

            Controls.Add(_suggest);
            _suggest.Picked += PickSuggestion;

            txtSearch.Enter += (s, e) => _allProducts = _productService.GetAll();
            txtSearch.LostFocus += (s, e) => _suggest.Hide();

            txtSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) btnSearch.PerformClick();
                else if (!_suggest.Visible) return;
                else if (e.KeyCode == Keys.Down) _suggest.MoveSelection(1);
                else if (e.KeyCode == Keys.Up) _suggest.MoveSelection(-1);
                else if (e.KeyCode == Keys.Escape) _suggest.Hide();
                else return;
                e.Handled = e.SuppressKeyPress = true;
            };

            btnSearch.Click += (s, e) =>
                PickSuggestion(_suggest.Visible ? _suggest.SelectedText : txtSearch.Text);

            txtSearch.TextChanged += (s, e) =>
            {
                if (_picking) return;
                _lastQuery = txtSearch.Text.Trim();
                ShowCurrent();
                UpdateSuggestions();
            };

            btnLowStock.Click += (s, e) =>
            {
                _suggest.Hide();
                Theme.SetChipChecked(btnLowStock, !Theme.IsChipChecked(btnLowStock));
                ShowCurrent();
            };

            foreach (var c in new Control[] { this, lblStatus })
                c.MouseDown += (s, e) => _suggest.Hide();

            ShowCurrent();
            Dock = DockStyle.Fill;
        }

        public void FocusSearch() => txtSearch.Focus();

        public void Reload()
        {
            _suggest.Hide();
            _allProducts = _productService.GetAll();
            ShowCurrent();
        }

        private void UpdateSuggestions()
        {
            string typed = txtSearch.Text.Trim();
            if (typed == "" || !txtSearch.Focused) { _suggest.Hide(); return; }

            bool lowOnly = Theme.IsChipChecked(btnLowStock);

            var matches = _allProducts
                .Where(p => !lowOnly || p.Quantity <= InventoryService.LowStockLevel)
                .Select(p => p.Name)
                .Where(n => n.Contains(typed, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(n => n.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
                .ThenBy(n => n)
                .Take(6)
                .ToList();

            _suggest.ShowSuggestions(typed, matches,
                _searchHost.Left, _searchHost.Bottom + 4, _searchHost.Width);
        }
        private void PickSuggestion(string text)
        {
            _picking = true;                      
            txtSearch.Text = text;
            txtSearch.SelectionStart = text.Length;
            _picking = false;
            _suggest.Hide();
            _lastQuery = text.Trim();
            ShowCurrent();
        }

        private void ShowCurrent()
        {
            bool lowOnly = Theme.IsChipChecked(btnLowStock);
            string query = _lastQuery;

            if (query == "" && !lowOnly)
            {
                dgvResults.DataSource = null;
                dgvResults.Visible = false;
                lblStatus.Text = "Type an item name to search, or turn on Low stock.";
                return;
            }

            List<Product> items;
            if (query == "")
            {
                items = _productService.GetLowStock();
            }
            else
            {
                items = _productService.SearchByName(query);
                if (lowOnly)
                    items = items.Where(p => p.Quantity <= InventoryService.LowStockLevel).ToList();
            }

            if (items.Count == 0)
            {
                lblStatus.Text = !lowOnly ? "No items found."
                    : query == "" ? "No items are low on stock."
                    : $"No low-stock items match \"{query}\".";
            }
            else
            {
                lblStatus.Text = !lowOnly ? $"{items.Count} item(s) found."
                    : query == "" ? $"{items.Count} item(s) need restocking."
                    : $"{items.Count} low-stock item(s) match \"{query}\".";
            }

            dgvResults.Visible = items.Count > 0;
            dgvResults.DataSource = items;

            var idCol = dgvResults.Columns["Id"];
            if (idCol != null)
                idCol.Visible = false;

            var priceCol = dgvResults.Columns["Price"];
            if (priceCol != null)
                priceCol.DefaultCellStyle.Format = "C2";
        }
    }
}