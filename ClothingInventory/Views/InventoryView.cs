using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Views
{
    public class InventoryView : UserControl
    {
        private const int BigRestock = 500;
        private const int BigQuantityChange = 500;
        private const decimal BigPrice = 10000m;
        private const decimal PriceJumpFactor = 4m;
        private int? _newItemId;

        private readonly ProductService _productService = new ProductService();
        private Product? _selected;
        private string? _pendingSource;
        private bool _removeImage;
        private bool _quiet;
        private DateTime _lastClick = DateTime.MinValue;

        private readonly Label lblLowStock = new() { Name = "lblLowStock" };

        private static bool IsLow(Product p) => p.Quantity <= InventoryService.LowStockLevel;

        private static readonly Color WarnColor = Color.FromArgb(146, 64, 14);   

        private readonly Label lblBanner = new() { Name = "lblBanner" };

        private readonly DataGridView dgvProducts = new() { Name = "dgvProducts" };
        private readonly Button btnShowDelisted = new() { Name = "btnShowDelisted" };
        private readonly PhotoBox pbPhoto = new() { Name = "pbPhoto" };
        private readonly Button btnChooseImage = new() { Name = "btnChooseImage", Text = "Choose image" };
        private readonly Button btnRemoveImage = new() { Name = "btnRemoveImage", Text = "Remove" };
        private readonly TextBox txtName = new() { Name = "txtName" };
        private readonly DropdownField ddCategory = new() { Name = "ddCategory" };
        private readonly DropdownField ddSize = new() { Name = "ddSize" };
        private readonly DropdownField ddColor = new() { Name = "ddColor" };
        private readonly DropdownField ddLocation = new() { Name = "ddLocation" };
        private readonly NumericUpDown nudPrice = new() { Name = "nudPrice", DecimalPlaces = 2, Maximum = 100000 };
        private readonly NumericUpDown nudQuantity = new() { Name = "nudQuantity", Maximum = InventoryService.MaxStock };
        private readonly NumericUpDown nudRestock = new() { Name = "nudRestock", Minimum = 1, Maximum = InventoryService.MaxStock, Value = 1 };
        private readonly Button btnAdd = new() { Name = "btnAdd", Text = "Confirm" };
        private readonly Button btnUpdate = new() { Name = "btnUpdate", Text = "Save changes" };
        private readonly Button btnClear = new() { Name = "btnClear", Text = "Clear" };
        private readonly Button btnRestock = new() { Name = "btnRestock", Text = "Restock" };
        private readonly Button btnDelist = new() { Name = "btnDelist", Text = "Delist item" };
        private readonly Button btnDelete = new() { Name = "btnDelete", Text = "Delete" };

        private SlideDrawer _drawer = null!;
        private readonly Panel pnlForm = new() { Name = "pnlForm" };
        private readonly Panel pnlEditOnly = new() { Name = "pnlEditOnly" };   
        private readonly Label lblItems = new() { Name = "lblItems", Text = "Items", AutoSize = true };

        private readonly Label lblQtyHint = new() { Name = "lblQtyHint", AutoSize = true };

        private readonly Button btnNewItem = new() { Name = "btnNewItem", Text = "Add Item" };
        private readonly Button btnEditItem = new() { Name = "btnEditItem", Text = "Edit" };
        private readonly Button btnCancelEdit = new() { Name = "btnCancelEdit", Text = "Cancel" };

        private enum Mode { Idle, Selected, Adding, Editing }
        private Mode _mode = Mode.Idle;

        public InventoryView()
        {
            Size = new Size(1112, 636);
            BackColor = Theme.Surface;
            Font = Theme.BodyMedium;
            AutoScroll = true;
            AutoScrollMinSize = new Size(1000, 660);

            const int margin = 24, pad = 24, panelW = 376, drawerW = panelW + 2 * pad;

            pnlForm.BackColor = Theme.Surface;
            pnlForm.AutoScroll = true;
            pnlEditOnly.BackColor = Theme.Surface;
            pnlForm.Paint += (s, e) =>
            {
                using var pen = new Pen(Theme.OutlineVariant);
                e.Graphics.DrawLine(pen, 0, 0, 0, pnlForm.Height);      
            };

            pnlEditOnly.Controls.AddRange(new Control[] { lblLowStock, btnRestock, btnDelist, btnDelete });
            pnlForm.Controls.AddRange(new Control[]
            {
                pbPhoto, btnChooseImage, btnRemoveImage, btnAdd, btnUpdate, btnClear, pnlEditOnly
            });

            Controls.AddRange(new Control[]
            {
                lblItems, btnShowDelisted, btnNewItem, btnEditItem, btnCancelEdit, dgvProducts
            });

            lblBanner.AutoSize = false;
            lblBanner.BackColor = Color.FromArgb(255, 243, 205);
            lblBanner.ForeColor = Color.FromArgb(146, 64, 14);
            lblBanner.Font = Theme.BodyMedium;
            lblBanner.TextAlign = ContentAlignment.MiddleLeft;
            lblBanner.Padding = new Padding(16, 0, 0, 0);
            lblBanner.Visible = false;
            Controls.Add(lblBanner);
            lblBanner.BringToFront();

            Theme.StyleControls(this);
            Theme.StyleControls(pnlForm);

            Theme.StyleFilterChip(btnShowDelisted, "Show delisted", "\uE7B3");
            Theme.StyleButton(btnNewItem, M3Button.Filled, "\uE710");
            Theme.StyleButton(btnEditItem, M3Button.Tonal, "\uE70F");
            Theme.StyleButton(btnCancelEdit, M3Button.Outlined, "\uE711");
            Theme.StyleButton(btnChooseImage, M3Button.Tonal, "\uE91B");
            Theme.StyleButton(btnRemoveImage, M3Button.Outlined, "\uE711");
            Theme.StyleButton(btnDelist, M3Button.Tonal, "");
            Theme.StyleButton(btnDelete, M3Button.Outlined, "\uE74D");
            Theme.StyleButton(btnAdd, M3Button.Filled, "");

            txtName.MaxLength = 100;
            ddCategory.SetItems(Options.Categories);
            ddSize.SetItems(Options.Sizes);
            ddColor.SetItems(Options.Colors);
            ddLocation.SetItems(Options.Locations);
            lblItems.Font = Theme.TitleMedium;
            lblItems.Location = new Point(margin, 40 - lblItems.GetPreferredSize(Size.Empty).Height / 2);
            btnShowDelisted.SetBounds(margin + lblItems.GetPreferredSize(Size.Empty).Width + 20, 24, 150, 32);

            lblBanner.SetBounds(margin, 64, dgvProducts.Width, 36);
            dgvProducts.SetBounds(margin, 72, Width - 2 * margin, Height - 72 - margin);
            dgvProducts.ReadOnly = true;
            dgvProducts.AllowUserToAddRows = false;
            dgvProducts.MultiSelect = false;
            Theme.ShowStockChips(dgvProducts, InventoryService.LowStockLevel);
            Photos.AddToGrid(dgvProducts);
            dgvProducts.CellFormatting += HighlightNewItem;

            pbPhoto.SetBounds(pad, margin, 88, 88);
            btnChooseImage.SetBounds(pad + 104, margin, 150, 40);
            btnRemoveImage.SetBounds(pad + 104, margin + 48, 110, 40);

            int y = margin + 88 + 16;
            y = Theme.Field(pnlForm, "Name", txtName, pad, y, panelW);
            Theme.Field(pnlForm, "Category", ddCategory, pad, y, 180);
            y = Theme.Field(pnlForm, "Size", ddSize, pad + 196, y, 180);
            Theme.Field(pnlForm, "Color", ddColor, pad, y, 180);
            y = Theme.Field(pnlForm, "Location", ddLocation, pad + 196, y, 180);
            Theme.Field(pnlForm, "Price", nudPrice, pad, y, 180);
            y = Theme.Field(pnlForm, "Quantity", nudQuantity, pad + 196, y, 180);

            lblQtyHint.Text = "Use Restock to add stock";
            lblQtyHint.Font = new Font(Theme.BodyMedium.FontFamily, 8f);
            lblQtyHint.ForeColor = Color.Gray;
            lblQtyHint.Location = new Point(pad + 196, y - 20);
            pnlForm.Controls.Add(lblQtyHint);
            y += 8;

            btnAdd.SetBounds(pad, y, 112, 40);
            btnUpdate.SetBounds(pad, y, 148, 40);
            btnClear.SetBounds(pad + 156, y, 100, 40);

            int restockY = y + 40 + 12;
            pnlEditOnly.SetBounds(pad, restockY, panelW, 156);

            lblLowStock.AutoSize = false;
            lblLowStock.TextAlign = ContentAlignment.MiddleLeft;
            lblLowStock.Padding = new Padding(10, 0, 0, 0);
            lblLowStock.Font = new Font(Theme.BodyMedium.FontFamily, 9f);
            lblLowStock.SetBounds(0, 0, panelW, 28);

            Theme.Field(pnlEditOnly, "Restock by", nudRestock, 0, 36, 120);
            btnRestock.SetBounds(136, 56, 130, 40);
            btnDelist.SetBounds(0, 112, 160, 40);
            btnDelete.SetBounds(168, 112, 110, 40);

            _drawer = new SlideDrawer(this, pnlForm, dgvProducts, drawerW, 0, margin);
            _drawer.Moved += PlaceToolbar;
            PlaceToolbar();
            ShowMode(true);

            dgvProducts.SelectionChanged += dgvProducts_SelectionChanged;
            dgvProducts.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) OpenEdit(); };
            btnNewItem.Click += (s, e) => OpenAdd();
            btnEditItem.Click += (s, e) => OpenEdit();
            btnCancelEdit.Click += (s, e) => CancelAction();

            btnShowDelisted.Click += (s, e) =>
            {
                if (!DiscardOk("Changing the filter")) return;
                Theme.SetChipChecked(btnShowDelisted, !Theme.IsChipChecked(btnShowDelisted));
                Reload();
            };
            btnChooseImage.Click += btnChooseImage_Click;
            btnRemoveImage.Click += (s, e) =>
            {
                _pendingSource = null;
                _removeImage = true;
                RefreshPhoto();
                UpdateSaveState();
            };
            txtName.TextChanged += (s, e) => { if (_pendingSource == null) RefreshPhoto(); };

            txtName.TextChanged += (s, e) => FieldsChanged();
            ddCategory.ValueChanged += (s, e) => FieldsChanged();
            ddSize.ValueChanged += (s, e) => FieldsChanged();
            ddColor.ValueChanged += (s, e) => FieldsChanged();
            ddLocation.ValueChanged += (s, e) => FieldsChanged();
            nudPrice.ValueChanged += (s, e) => FieldsChanged();
            nudQuantity.ValueChanged += (s, e) => FieldsChanged();

            btnAdd.Click += btnAdd_Click;
            btnUpdate.Click += btnUpdate_Click;
            btnRestock.Click += btnRestock_Click;
            btnDelist.Click += btnDelist_Click;
            btnDelete.Click += btnDelete_Click;
            btnClear.Click += (s, e) =>
            {
                if (!DiscardOk("Clearing the form")) return;

                if (_mode == Mode.Adding)
                {
                    ResetForm();                 
                    SetMode(Mode.Adding);        
                    return;
                }
                ClearFields();
            };

            ResetForm();
            Dock = DockStyle.Fill;
        }
        private void PlaceToolbar()
        {
            int right = dgvProducts.Right;
            btnCancelEdit.Location = new Point(right - btnCancelEdit.Width, 20);
            btnEditItem.Location = new Point(btnCancelEdit.Left - 8 - btnEditItem.Width, 20);
            btnNewItem.Location = new Point(btnEditItem.Left - 8 - btnNewItem.Width, 20);

            lblBanner.Left = dgvProducts.Left;
            lblBanner.Width = dgvProducts.Width;
        }
        private void SetMode(Mode m)
        {
            _mode = m;
            if (_drawer == null) return;

            bool open = m == Mode.Adding || m == Mode.Editing;
            if (open)
            {
                ShowMode(m == Mode.Adding);     
                _drawer.Open();
            }
            else _drawer.Close();

            btnNewItem.Enabled = m == Mode.Idle;
            btnEditItem.Enabled = m == Mode.Selected;
            btnCancelEdit.Enabled = m != Mode.Idle;
            dgvProducts.Enabled = m != Mode.Adding;

            nudQuantity.Enabled = m == Mode.Adding;
            lblQtyHint.Visible = m == Mode.Editing;
        }

        private void ShowMode(bool adding)
        {
            btnAdd.Visible = adding;
            btnUpdate.Visible = !adding;
            pnlEditOnly.Visible = !adding;
        }

        private void OpenAdd()
        {
            if (_mode != Mode.Idle) return;
            if (!DiscardOk("Adding a new item")) return;
            ResetForm();                        
            SetMode(Mode.Adding);
        }

        private void OpenEdit()
        {
            if (_selected == null)
            {
                Theme.Snack(this, "Select an item in the list first.", true);
                return;
            }
            SetMode(Mode.Editing);
        }

        private void CancelAction()
        {
            if (!DiscardOk("Cancelling")) return;
            ResetForm();
        }

        public void Reload()
        {
            int? keep = _selected?.Id;
            LoadProducts();
            NotifyLowStock();

            if (keep != null && SelectRowById(keep.Value)) return;
            ResetForm();
        }

        private static void TuneColumns(DataGridView g)
        {
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            void W(string name, int weight, int min)
            {
                var col = g.Columns[name];
                if (col == null) return;

                col.FillWeight = weight;
                col.MinimumWidth = min;
            }

            W("Name", 140, 90);
            W("Category", 100, 80);
            W("Size", 60, 50);
            W("Color", 80, 60);
            W("Location", 100, 80);
            W("Price", 80, 70);
            W("Quantity", 90, 100);
        }

        private static bool SameText(string? a, string? b) =>
            string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

        private bool IsDirty()
        {
            if (_pendingSource != null || _removeImage) return true;

            if (_selected == null)
                return txtName.Text.Trim() != "" || ddCategory.Value != "" || ddSize.Value != "" ||
                       ddColor.Value != "" || ddLocation.Value != "" ||
                       nudPrice.Value != 0 || nudQuantity.Value != 0;

            var p = _selected;
            return txtName.Text.Trim() != (p.Name ?? "").Trim() ||
                   !SameText(ddCategory.Value, p.Category) ||
                   !SameText(ddSize.Value, p.Size) ||
                   !SameText(ddColor.Value, p.Color) ||
                   !SameText(ddLocation.Value, p.Location) ||
                   nudPrice.Value != p.Price ||
                   nudQuantity.Value != p.Quantity;
        }

        private bool DiscardOk(string action)
        {
            if (!IsDirty()) return true;

            return Theme.Confirm(FindForm()!, "Discard your changes?",
                $"You have unsaved changes. {action} will discard them.",
                "Discard", "Keep editing", "\uE7BA", danger: true);
        }

        public bool ConfirmLeave()
        {
            if (!IsDirty()) return true;

            return Theme.Confirm(FindForm()!, "Discard your changes?",
                "You have unsaved changes in Inventory. If you leave now they will be lost.",
                "Discard", "Keep editing", "\uE7BA", danger: true);
        }

        private bool ConfirmRisky(Product? before, Product after)
        {
            var notes = new List<string>();

            if (before == null)
            {
                if (after.Quantity >= BigQuantityChange)
                    notes.Add($"a starting stock of {after.Quantity:N0} units");
            }
            else
            {
                if (Math.Abs(after.Quantity - before.Quantity) >= BigQuantityChange)
                    notes.Add($"stock changing from {before.Quantity:N0} to {after.Quantity:N0}");

                if (before.Price > 0 &&
                    (after.Price >= before.Price * PriceJumpFactor || after.Price <= before.Price / PriceJumpFactor))
                    notes.Add($"the price changing from {before.Price:C} to {after.Price:C}");
            }

            if (after.Price >= BigPrice && (before == null || before.Price < BigPrice))
                notes.Add($"a price of {after.Price:C}");

            if (notes.Count == 0) return true;

            return Theme.Confirm(FindForm()!, "Please double-check",
                "This looks unusual: " + string.Join(" and ", notes) + ". Save it anyway?",
                "Save", "Go back", "\uE7BA");
        }

        private bool TooSoon()
        {
            var now = DateTime.UtcNow;
            if ((now - _lastClick).TotalMilliseconds < 600) return true;
            _lastClick = now;
            return false;
        }

        private void LoadProducts()
        {
            _quiet = true;
            try
            {
                dgvProducts.DataSource = _productService.GetAll(Theme.IsChipChecked(btnShowDelisted));

                var idCol = dgvProducts.Columns["Id"];
                if (idCol != null)
                    idCol.Visible = false;

                var priceCol = dgvProducts.Columns["Price"];
                if (priceCol != null)
                    priceCol.DefaultCellStyle.Format = "C2";

                TuneColumns(dgvProducts);
            }
            finally
            {
                _quiet = false;
            }
        }

        private void dgvProducts_SelectionChanged(object? sender, EventArgs e)
        {
            if (_quiet) return;
            if (dgvProducts.SelectedRows.Count == 0) return;
            if (dgvProducts.SelectedRows[0].DataBoundItem is not Product p) return;
            if (p.Id != _selected?.Id && IsDirty() && !DiscardOk("Selecting another item"))
            {
                _quiet = true;
                try
                {
                    if (_selected != null) SelectRowById(_selected.Id);
                    else dgvProducts.ClearSelection();
                }
                finally
                {
                    _quiet = false;
                }
                return;
            }

            _selected = p;
            _pendingSource = null;
            _removeImage = false;

            txtName.Text = p.Name;
            ddCategory.Value = p.Category;
            ddSize.Value = p.Size;
            ddColor.Value = p.Color;
            ddLocation.Value = p.Location;
            nudPrice.Value = p.Price;
            nudQuantity.Maximum = Math.Max(InventoryService.MaxStock, p.Quantity);
            nudQuantity.Value = p.Quantity;

            UpdateRestockState();
            btnDelist.Enabled = true;
            UpdateDeleteState();
            btnDelist.Text = p.IsActive ? "Delist item" : "Relist item";

            RefreshPhoto();
            UpdateSaveState();
            if (_mode == Mode.Idle) SetMode(Mode.Selected);
        }

        private void RefreshPhoto()
        {
            string label = txtName.Text;

            if (_pendingSource != null)
                pbPhoto.ShowFile(_pendingSource, label);
            else if (!_removeImage && _selected != null && _selected.ImagePath != "")
                pbPhoto.ShowStored(_selected.ImagePath, label);
            else
                pbPhoto.ShowPlaceholder(label);
        }

        private void btnChooseImage_Click(object? sender, EventArgs e)
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Choose a product photo",
                Filter = ImageStore.Filter,
                CheckFileExists = true
            };
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

            string? problem = ImageStore.Check(dialog.FileName);
            if (problem != null)
            {
                Theme.Snack(this, problem, true);
                return;
            }

            _pendingSource = dialog.FileName;
            _removeImage = false;
            RefreshPhoto();
            UpdateSaveState();
        }

        private string? ResolveImage(bool forNewItem, out bool imported)
        {
            imported = false;

            if (_pendingSource != null)
            {
                try
                {
                    string name = ImageStore.Import(_pendingSource);
                    imported = true;
                    return name;
                }
                catch
                {
                    Theme.Snack(this, "The image could not be saved. Please choose another file.", true);
                    return null;
                }
            }

            if (_removeImage || forNewItem) return "";
            return _selected?.ImagePath ?? "";
        }
        private void UpdateRestockState()
        {
            if (_selected == null)
            {
                btnRestock.Enabled = false;
                nudRestock.Enabled = false;
                lblLowStock.Text = "";
                lblLowStock.BackColor = Color.Transparent;
                return;
            }

            bool low = IsLow(_selected);
            btnRestock.Enabled = low;
            nudRestock.Enabled = low;

            if (low)
            {
                lblLowStock.BackColor = Color.FromArgb(255, 243, 205);
                lblLowStock.ForeColor = WarnColor;
                lblLowStock.Text = _selected.Quantity == 0
                    ? "⚠  Out of stock. Restock now."
                    : $"⚠  Low stock: {_selected.Quantity} left. Restock now.";
            }
            else
            {
                lblLowStock.BackColor = Color.Transparent;
                lblLowStock.ForeColor = Color.Gray;
                lblLowStock.Text = $"Restock is available once stock is {InventoryService.LowStockLevel} or lower.";
            }
        }

        private void btnAdd_Click(object? sender, EventArgs e)
        {
            if (TooSoon()) return;
            if (!ValidateFields()) return;

            var product = ReadFields();
            if (!ConfirmRisky(null, product)) return;

            if (!Theme.ConfirmNewItem(FindForm()!)) return;

            string? image = ResolveImage(true, out bool imported);
            if (image == null) return;
            product.ImagePath = image;

            var result = _productService.AddProduct(product);
            Theme.Snack(this, result.Message, !result.Success);

            if (!result.Success)
            {
                if (imported) ImageStore.Delete(image);
                return;
            }

            _newItemId = product.Id;
            LoadProducts();
            ResetForm();
            NotifyLowStock();
            ShowNewItem();
        }

        private void btnUpdate_Click(object? sender, EventArgs e)
        {
            if (TooSoon()) return;
            if (_selected == null) return;
            if (!ValidateFields()) return;

            var old = _selected;
            var product = ReadFields();
            product.Id = old.Id;
            product.IsActive = old.IsActive;
            if (!ConfirmRisky(old, product)) return;

            bool confirm = Theme.Confirm(FindForm()!, "Save changes?",
                "Do you really want to save the changes?", "Save", "Go back", "\uE74E");
            if (!confirm) return;

            string? image = ResolveImage(false, out bool imported);
            if (image == null) return;
            product.ImagePath = image;

            var result = _productService.UpdateProduct(product);
            Theme.Snack(this, result.Message, !result.Success);

            if (!result.Success)
            {
                if (imported) ImageStore.Delete(image);
                return;
            }

            if (old.ImagePath != "" && old.ImagePath != image)
                ImageStore.Delete(old.ImagePath);
            _selected = product;
            _pendingSource = null;
            _removeImage = false;

            LoadProducts();
            NotifyLowStock();

            if (SelectRowById(old.Id)) { SetMode(Mode.Selected); UpdateRestockState(); }
            else ResetForm();
        }

        private void btnRestock_Click(object? sender, EventArgs e)
        {
            if (TooSoon()) return;
            if (_selected == null || !IsLow(_selected)) return;
            if (!DiscardOk("Restocking")) return;

            int amount = (int)nudRestock.Value;
            if (amount >= BigRestock)
            {
                bool yes = Theme.Confirm(FindForm()!, "Add a large amount of stock?",
                    $"Add {amount:N0} units to \"{_selected.Name}\"? It currently has {_selected.Quantity:N0}. " +
                    "Check there is no extra zero.", "Add stock", "Go back", "\uE710");
                if (!yes) return;
            }

            int id = _selected.Id;
            var result = _productService.Restock(id, amount);
            Theme.Snack(this, result.Message, !result.Success);

            if (result.Success)
            {
                LoadProducts();
                if (!SelectRowById(id)) ResetForm();
                else RefreshSelectedFromGrid(id);   
                NotifyLowStock();
                nudRestock.Value = 1;
            }
        }

        private void btnDelist_Click(object? sender, EventArgs e)
        {
            if (TooSoon()) return;
            if (_selected == null) return;
            if (!DiscardOk("Delisting")) return;

            var p = _selected;
            (bool Success, string Message) result;

            if (p.IsActive)
            {
                bool yes = Theme.Confirm(FindForm()!, "Delist this item?",
                    $"\"{p.Name}\" ({p.Size}, {p.Color}) will be hidden from customers and from search. " +
                    "Its sales history is kept and you can relist it at any time.",
                    "Delist", glyph: "\uED1A");
                if (!yes) return;
                result = _productService.Delist(p);
            }
            else
            {
                result = _productService.Relist(p);
            }

            Theme.Snack(this, result.Message, !result.Success);
            if (!result.Success) return;

            LoadProducts();
            NotifyLowStock();
            if (!SelectRowById(p.Id)) ResetForm();
        }

        private void btnDelete_Click(object? sender, EventArgs e)
        {
            if (TooSoon()) return;
            if (_selected == null) return;
            if (!DiscardOk("Deleting")) return;

            var p = _selected;
            bool yes = Theme.Confirm(FindForm()!, "Delete this item permanently?",
                $"\"{p.Name}\" ({p.Size}, {p.Color}) will be removed for good and this can't be undone. " +
                "Items that have been sold can't be deleted; delist those instead.",
                "Delete", glyph: "\uE74D", danger: true);
            if (!yes) return;

            var result = _productService.Delete(p);
            Theme.Snack(this, result.Message, !result.Success);

            if (result.Success)
            {
                LoadProducts();
                NotifyLowStock();
                ResetForm();                     
            }
        }

        private void UpdateConfirmState()
        {
            btnAdd.Enabled =
                !string.IsNullOrWhiteSpace(txtName.Text) &&
                ddCategory.Value != "" &&
                ddSize.Value != "" &&
                ddColor.Value != "" &&
                ddLocation.Value != "" &&
                nudPrice.Value > 0;
        }

        private void FieldsChanged()
        {
            UpdateConfirmState();
            UpdateSaveState();
        }

        private void UpdateSaveState()
        {
            btnUpdate.Enabled = _selected != null && IsDirty();
        }

        private bool ValidateFields()
        {
            Control? first = null;
            void Fail(Control input, string message)
            {
                Theme.SetError(input, message);
                first ??= input;
            }

            foreach (var c in new Control[] { txtName, ddCategory, ddSize, ddColor, ddLocation, nudPrice })
                Theme.SetError(c, null);

            if (string.IsNullOrWhiteSpace(txtName.Text)) Fail(txtName, "Name is required");
            if (ddCategory.Value == "") Fail(ddCategory, "Select a category");
            if (ddSize.Value == "") Fail(ddSize, "Select a size");
            if (ddColor.Value == "") Fail(ddColor, "Select a color");
            if (ddLocation.Value == "") Fail(ddLocation, "Select a location");
            if (nudPrice.Value <= 0) Fail(nudPrice, "Price must be above 0");

            if (first == null) return true;

            first.Focus();
            Theme.Snack(this, "Please fix the highlighted fields.", true);
            return false;
        }

        private Product ReadFields() => new Product
        {
            Name = txtName.Text.Trim(),
            Category = ddCategory.Value,
            Size = ddSize.Value,
            Color = ddColor.Value,
            Location = ddLocation.Value,
            Price = nudPrice.Value,
            Quantity = (int)nudQuantity.Value
        };

        private bool SelectRowById(int id)
        {
            foreach (DataGridViewRow row in dgvProducts.Rows)
            {
                if (row.DataBoundItem is Product p && p.Id == id)
                {
                    row.Selected = true;
                    dgvProducts.CurrentCell = row.Cells["Name"];
                    return true;
                }
            }
            return false;
        }

        private void HighlightNewItem(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.CellStyle == null) return;

            if (dgvProducts.Rows[e.RowIndex].DataBoundItem is Product p && p.Id == _newItemId)
            {
                e.CellStyle.BackColor = Color.FromArgb(225, 210, 250);          
                e.CellStyle.SelectionBackColor = Color.FromArgb(208, 188, 255);
            }
        }

        private void ShowNewItem()
        {
            foreach (DataGridViewRow row in dgvProducts.Rows)
            {
                if (row.DataBoundItem is Product p && p.Id == _newItemId)
                {
                    
                    dgvProducts.FirstDisplayedScrollingRowIndex = Math.Max(0, row.Index - 2);
                    break;
                }
            }
            dgvProducts.Invalidate();
        }

        private void RefreshSelectedFromGrid(int id)
        {
            foreach (DataGridViewRow row in dgvProducts.Rows)
            {
                if (row.DataBoundItem is Product p && p.Id == id)
                {
                    _selected = p;
                    nudQuantity.Maximum = Math.Max(InventoryService.MaxStock, p.Quantity);
                    nudQuantity.Value = p.Quantity;
                    UpdateRestockState();
                    UpdateSaveState();
                    return;
                }
            }
        }

        private void ClearFields()
        {
            _pendingSource = null;
            _removeImage = false;

            txtName.Clear();
            ddCategory.Value = "";
            ddSize.Value = "";
            ddColor.Value = "";
            ddLocation.Value = "";
            nudPrice.Value = 0;

            if (_mode == Mode.Adding) nudQuantity.Value = 0;   

            foreach (var c in new Control[] { txtName, ddCategory, ddSize, ddColor, ddLocation, nudPrice })
                Theme.SetError(c, null);

            RefreshPhoto();
            FieldsChanged();
            txtName.Focus();
        }
        private void ResetForm()
        {
            _selected = null;
            _pendingSource = null;
            _removeImage = false;
            dgvProducts.ClearSelection();

            txtName.Clear();
            ddCategory.Value = "";
            ddSize.Value = "";
            ddColor.Value = "";
            ddLocation.Value = "";
            nudPrice.Value = 0;
            nudQuantity.Value = 0;
            nudQuantity.Maximum = InventoryService.MaxStock;
            nudRestock.Value = 1;

            foreach (var c in new Control[] { txtName, ddCategory, ddSize, ddColor, ddLocation, nudPrice })
                Theme.SetError(c, null);

            btnUpdate.Enabled = false;
            UpdateRestockState();
            btnDelist.Enabled = false;
            btnDelete.Enabled = false;
            btnDelist.Text = "Delist item";

            RefreshPhoto();
            UpdateConfirmState();
            SetMode(Mode.Idle);
        }
        private void NotifyLowStock()
        {
            var low = dgvProducts.Rows.Cast<DataGridViewRow>()
                .Select(r => r.DataBoundItem as Product)
                .Where(p => p != null && p.IsActive && IsLow(p))
                .Select(p => p!)
                .ToList();

            if (low.Count == 0)
            {
                lblBanner.Visible = false;
                dgvProducts.Top = 72;
                dgvProducts.Height = Height - 72 - 24;
                return;
            }

            string msg = low.Count == 1
                ? $"Low stock: {low[0].Name} ({low[0].Quantity} left)"
                : $"{low.Count} items are low on stock: " +
                  string.Join(", ", low.Take(2).Select(p => $"{p.Name} ({p.Quantity})")) +
                  (low.Count > 2 ? $" +{low.Count - 2} more" : "");

            lblBanner.Text = "⚠  " + msg;
            lblBanner.Visible = true;
            dgvProducts.Top = 108;
            dgvProducts.Height = Height - 108 - 24;
        }

        private void UpdateDeleteState()
        {
            btnDelete.Enabled = _selected != null && !_productService.HasSales(_selected.Id);
        }
    }
}