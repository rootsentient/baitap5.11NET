using System.ComponentModel;
using System.Text;

namespace LabEquipmentCheckout;

public class Loan
{
    public string Id { get; set; } = "";
    public string StudentId { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string Equipment { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public DateTime BorrowDate { get; set; } = DateTime.Today;
    public DateTime DueDate { get; set; } = DateTime.Today.AddDays(7);
    public DateTime? ReturnDate { get; set; }

    // Tính tự động: có ngày trả => Đã trả; chưa trả và hạn < hôm nay => Quá hạn
    public string Status => ReturnDate.HasValue ? "Đã trả"
        : DueDate.Date < DateTime.Today ? "Quá hạn" : "Đang mượn";
    public bool IsOverdue => !ReturnDate.HasValue && DueDate.Date < DateTime.Today;
}

public class MainForm : Form
{
    static readonly string[] Equipments = { "Máy chiếu", "Laptop", "Oscilloscope", "Bộ KIT Arduino", "Đồng hồ vạn năng", "Router Cisco" };
    static readonly string[] FilterItems = { "Tất cả", "Đang mượn", "Quá hạn", "Đã trả" };
    const string DateFmt = "dd/MM/yyyy";

    readonly BindingList<Loan> _all = new();
    readonly BindingList<Loan> _view = new();
    readonly BindingSource _bs = new();
    readonly ErrorProvider _ep = new() { BlinkStyle = ErrorBlinkStyle.NeverBlink };

    readonly TextBox txtId = new(), txtStudentId = new(), txtStudentName = new(), txtSearch = new();
    readonly TextBox txtStatus = new() { ReadOnly = true };
    readonly ComboBox cboEquipment = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly NumericUpDown nudQty = new() { Minimum = 0, Maximum = 1000, Value = 1 };
    readonly DateTimePicker dtpBorrow = new() { Format = DateTimePickerFormat.Custom, CustomFormat = DateFmt };
    readonly DateTimePicker dtpDue = new() { Format = DateTimePickerFormat.Custom, CustomFormat = DateFmt };
    readonly DateTimePicker dtpReturn = new() { Format = DateTimePickerFormat.Custom, CustomFormat = DateFmt, ShowCheckBox = true };
    readonly ComboBox cboFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly DataGridView grid = new();
    readonly ToolStripStatusLabel lblStatus = new();

    Loan _current;
    bool _suspend;

    public MainForm()
    {
        Text = "Lab Equipment Checkout";
        Size = new Size(1050, 700);
        MinimumSize = new Size(860, 580);
        StartPosition = FormStartPosition.CenterScreen;

        cboEquipment.Items.AddRange(Equipments);
        cboFilter.Items.AddRange(FilterItems);
        cboFilter.SelectedIndex = 0;

        BuildLayout();
        SeedData();

        _bs.DataSource = _view;
        grid.DataSource = _bs;

        grid.SelectionChanged += (s, e) => LoadSelected();
        grid.CellFormatting += (s, e) =>
        {
            if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].DataBoundItem is Loan l && l.IsOverdue)
                e.CellStyle.ForeColor = Color.Firebrick;
        };
        txtSearch.TextChanged += (s, e) => ApplyFilter();
        cboFilter.SelectedIndexChanged += (s, e) => ApplyFilter();

        ApplyFilter();
        ClearForm();
    }

    // ---------- UI ----------
    void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var input = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4 };
        input.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        input.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        AddField(input, "Mã phiếu:", txtId, 0, 0);
        AddField(input, "Mã sinh viên:", txtStudentId, 2, 0);
        AddField(input, "Họ tên SV:", txtStudentName, 0, 1);
        AddField(input, "Thiết bị:", cboEquipment, 2, 1);
        AddField(input, "Số lượng:", nudQty, 0, 2);
        AddField(input, "Tình trạng:", txtStatus, 2, 2);
        AddField(input, "Ngày mượn:", dtpBorrow, 0, 3);
        AddField(input, "Hạn trả:", dtpDue, 2, 3);
        AddField(input, "Ngày trả thực tế:", dtpReturn, 0, 4);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        btns.Controls.AddRange(new Control[]
        {
            Btn("Thêm", (s, e) => AddItem()),
            Btn("Cập nhật", (s, e) => UpdateItem()),
            Btn("Xóa", (s, e) => DeleteItem()),
            Btn("Đánh dấu đã trả", (s, e) => MarkReturned()),
            Btn("Làm mới", (s, e) => ClearForm()),
        });

        txtSearch.Width = 220;
        var filter = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        filter.Controls.AddRange(new Control[]
        {
            Lbl("Tìm (mã SV/thiết bị):"), txtSearch,
            Lbl("Tình trạng:"), cboFilter,
            Btn("Xóa lọc", (s, e) => { txtSearch.Clear(); cboFilter.SelectedIndex = 0; }),
        });

        grid.Dock = DockStyle.Fill;
        grid.AutoGenerateColumns = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.RowHeadersVisible = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.BackgroundColor = SystemColors.Window;
        grid.Columns.Add(Col("Mã phiếu", "Id", 60));
        grid.Columns.Add(Col("Mã SV", "StudentId", 70));
        grid.Columns.Add(Col("Họ tên", "StudentName", 110));
        grid.Columns.Add(Col("Thiết bị", "Equipment", 110));
        grid.Columns.Add(Col("SL", "Quantity", 35));
        grid.Columns.Add(Col("Ngày mượn", "BorrowDate", 80, DateFmt));
        grid.Columns.Add(Col("Hạn trả", "DueDate", 80, DateFmt));
        grid.Columns.Add(Col("Ngày trả", "ReturnDate", 80, DateFmt));
        grid.Columns.Add(Col("Tình trạng", "Status", 75));

        root.Controls.Add(input, 0, 0);
        root.Controls.Add(btns, 0, 1);
        root.Controls.Add(filter, 0, 2);
        root.Controls.Add(grid, 0, 3);

        var menu = new MenuStrip();
        var file = new ToolStripMenuItem("Tệp");
        file.DropDownItems.Add(new ToolStripMenuItem("Xuất CSV...", null, (s, e) => ExportCsv()));
        file.DropDownItems.Add(new ToolStripMenuItem("Thoát", null, (s, e) => Close()));
        menu.Items.Add(file);

        var status = new StatusStrip();
        status.Items.Add(lblStatus);

        Controls.Add(root);
        Controls.Add(status);
        Controls.Add(menu);
        MainMenuStrip = menu;
    }

    static void AddField(TableLayoutPanel t, string label, Control c, int col, int row, int span = 1)
    {
        t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, col, row);
        c.Dock = DockStyle.Fill;
        t.Controls.Add(c, col + 1, row);
        if (span > 1) t.SetColumnSpan(c, span);
    }

    static Label Lbl(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(8, 7, 3, 0) };

    static Button Btn(string text, EventHandler h)
    {
        var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(90, 30) };
        b.Click += h;
        return b;
    }

    static DataGridViewTextBoxColumn Col(string header, string prop, float weight, string fmt = null)
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, FillWeight = weight };
        if (fmt != null) c.DefaultCellStyle.Format = fmt;
        return c;
    }

    // ---------- Data ----------
    void SeedData()
    {
        var t = DateTime.Today;
        _all.Add(new Loan { Id = "PM001", StudentId = "SV2021001", StudentName = "Nguyễn Văn An", Equipment = "Laptop", Quantity = 1, BorrowDate = t.AddDays(-10), DueDate = t.AddDays(-3) });
        _all.Add(new Loan { Id = "PM002", StudentId = "SV2021002", StudentName = "Trần Thị Bích", Equipment = "Bộ KIT Arduino", Quantity = 2, BorrowDate = t.AddDays(-2), DueDate = t.AddDays(5) });
        _all.Add(new Loan { Id = "PM003", StudentId = "SV2021003", StudentName = "Lê Minh Cường", Equipment = "Oscilloscope", Quantity = 1, BorrowDate = t.AddDays(-14), DueDate = t.AddDays(-7), ReturnDate = t.AddDays(-8) });
        _all.Add(new Loan { Id = "PM004", StudentId = "SV2021004", StudentName = "Phạm Thu Dung", Equipment = "Máy chiếu", Quantity = 1, BorrowDate = t, DueDate = t.AddDays(2) });
    }

    void ApplyFilter()
    {
        string kw = txtSearch.Text.Trim();
        IEnumerable<Loan> q = _all;
        if (kw.Length > 0)
            q = q.Where(l => l.StudentId.Contains(kw, StringComparison.CurrentCultureIgnoreCase)
                          || l.Equipment.Contains(kw, StringComparison.CurrentCultureIgnoreCase));
        if (cboFilter.SelectedIndex > 0)
            q = q.Where(l => l.Status == (string)cboFilter.SelectedItem);
        var list = q.OrderBy(l => l.Id).ToList();

        _suspend = true;
        _view.RaiseListChangedEvents = false;
        _view.Clear();
        foreach (var l in list) _view.Add(l);
        _view.RaiseListChangedEvents = true;
        _view.ResetBindings();

        int i = _current == null ? -1 : _view.IndexOf(_current);
        grid.ClearSelection();
        if (i >= 0)
        {
            grid.CurrentCell = grid.Rows[i].Cells[0];
            grid.Rows[i].Selected = true;
        }
        else _current = null;
        _suspend = false;

        lblStatus.Text = $"Tổng số phiếu: {_all.Count}  |  Quá hạn: {_all.Count(l => l.IsOverdue)}  |  Đang hiển thị: {_view.Count}";
    }

    void LoadSelected()
    {
        if (_suspend || grid.SelectedRows.Count == 0) return;
        if (grid.SelectedRows[0].DataBoundItem is not Loan l) return;
        _current = l;
        ShowItem(l);
    }

    void ShowItem(Loan l)
    {
        _ep.Clear();
        txtId.Text = l.Id;
        txtStudentId.Text = l.StudentId;
        txtStudentName.Text = l.StudentName;
        cboEquipment.SelectedItem = l.Equipment;
        nudQty.Value = Math.Clamp(l.Quantity, (int)nudQty.Minimum, (int)nudQty.Maximum);
        dtpBorrow.Value = l.BorrowDate;
        dtpDue.Value = l.DueDate;
        dtpReturn.Checked = l.ReturnDate.HasValue;
        if (l.ReturnDate.HasValue) dtpReturn.Value = l.ReturnDate.Value;
        txtStatus.Text = l.Status;
    }

    void ClearForm()
    {
        _current = null;
        _ep.Clear();
        txtId.Clear(); txtStudentId.Clear(); txtStudentName.Clear(); txtStatus.Clear();
        cboEquipment.SelectedIndex = -1;
        nudQty.Value = 1;
        dtpBorrow.Value = DateTime.Today;
        dtpDue.Value = DateTime.Today.AddDays(7);
        dtpReturn.Checked = false;
        grid.ClearSelection();
        txtId.Focus();
    }

    void Fill(Loan l)
    {
        l.Id = txtId.Text.Trim();
        l.StudentId = txtStudentId.Text.Trim();
        l.StudentName = txtStudentName.Text.Trim();
        l.Equipment = (string)cboEquipment.SelectedItem;
        l.Quantity = (int)nudQty.Value;
        l.BorrowDate = dtpBorrow.Value.Date;
        l.DueDate = dtpDue.Value.Date;
        l.ReturnDate = dtpReturn.Checked ? dtpReturn.Value.Date : (DateTime?)null;
    }

    // ---------- Validation ----------
    bool ValidateForm(Loan current)
    {
        _ep.Clear();
        bool ok = true;
        void Err(Control c, string msg) { _ep.SetError(c, msg); ok = false; }

        string id = txtId.Text.Trim();
        if (id == "") Err(txtId, "Bắt buộc nhập mã phiếu");
        else if (_all.Any(l => l.Id.Equals(id, StringComparison.OrdinalIgnoreCase) && !ReferenceEquals(l, current)))
            Err(txtId, "Mã phiếu đã tồn tại");

        if (txtStudentId.Text.Trim() == "") Err(txtStudentId, "Mã sinh viên không được để trống");
        if (cboEquipment.SelectedIndex < 0) Err(cboEquipment, "Hãy chọn thiết bị");
        if (nudQty.Value <= 0) Err(nudQty, "Số lượng phải lớn hơn 0");
        if (dtpDue.Value.Date < dtpBorrow.Value.Date) Err(dtpDue, "Hạn trả không được trước ngày mượn");
        if (dtpReturn.Checked && dtpReturn.Value.Date < dtpBorrow.Value.Date)
            Err(dtpReturn, "Ngày trả thực tế không được trước ngày mượn");
        return ok;
    }

    // ---------- Actions ----------
    static bool Confirm(string msg) =>
        MessageBox.Show(msg, "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    void AddItem()
    {
        if (!ValidateForm(null)) return;
        if (!Confirm("Thêm phiếu mượn mới?")) return;
        var l = new Loan();
        Fill(l);
        _all.Add(l);
        _current = l;
        ApplyFilter();
        if (_current != null) ShowItem(_current);
    }

    void UpdateItem()
    {
        if (_current == null) { MessageBox.Show("Hãy chọn một phiếu trong danh sách."); return; }
        if (!ValidateForm(_current)) return;
        if (!Confirm("Cập nhật phiếu này?")) return;
        Fill(_current);
        ApplyFilter();
        if (_current != null) ShowItem(_current);
    }

    void DeleteItem()
    {
        if (_current == null) { MessageBox.Show("Hãy chọn một phiếu trong danh sách."); return; }
        if (!Confirm($"Xóa phiếu {_current.Id}?")) return;
        _all.Remove(_current);
        _current = null;
        ApplyFilter();
        ClearForm();
    }

    void MarkReturned()
    {
        if (_current == null) { MessageBox.Show("Hãy chọn một phiếu trong danh sách."); return; }
        if (_current.ReturnDate.HasValue) { MessageBox.Show("Phiếu này đã được trả."); return; }
        if (DateTime.Today < _current.BorrowDate.Date)
        {
            MessageBox.Show("Ngày hiện tại trước ngày mượn, không thể đánh dấu đã trả.");
            return;
        }
        if (!Confirm($"Đánh dấu phiếu {_current.Id} đã trả hôm nay ({DateTime.Today:dd/MM/yyyy})?")) return;
        _current.ReturnDate = DateTime.Today;
        ApplyFilter();
        if (_current != null) ShowItem(_current);
    }

    // ---------- CSV ----------
    static string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

    void ExportCsv()
    {
        using var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"phieu_muon_{DateTime.Now:yyyyMMdd_HHmm}.csv" };
        if (dlg.ShowDialog() != DialogResult.OK) return;
        var sb = new StringBuilder();
        sb.AppendLine("Mã phiếu,Mã SV,Họ tên,Thiết bị,Số lượng,Ngày mượn,Hạn trả,Ngày trả thực tế,Tình trạng");
        foreach (var l in _view)
            sb.AppendLine(string.Join(",", new[]
            {
                l.Id, l.StudentId, l.StudentName, l.Equipment, l.Quantity.ToString(),
                l.BorrowDate.ToString(DateFmt), l.DueDate.ToString(DateFmt),
                l.ReturnDate?.ToString(DateFmt) ?? "", l.Status
            }.Select(Q)));
        try
        {
            File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
            MessageBox.Show($"Đã xuất {_view.Count} phiếu.");
        }
        catch (IOException ex) { MessageBox.Show("Không ghi được file: " + ex.Message); }
    }
}
