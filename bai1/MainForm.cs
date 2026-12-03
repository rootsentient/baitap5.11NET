using System.ComponentModel;
using System.Text;
using System.Text.RegularExpressions;

namespace ClinicAppointmentManager;

public class Appointment
{
    public string Id { get; set; } = "";
    public string PatientName { get; set; } = "";
    public string Phone { get; set; } = "";
    public DateTime Time { get; set; }
    public string Doctor { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "Chờ khám";
}

public class MainForm : Form
{
    static readonly string[] Statuses = { "Chờ khám", "Đang khám", "Hoàn tất", "Đã hủy" };
    static readonly string[] Doctors = { "BS. Nguyễn Văn An", "BS. Trần Thị Bình", "BS. Lê Minh Châu", "BS. Phạm Quốc Dũng" };
    static readonly Regex PhoneRx = new(@"^(0|\+84)[0-9]{9}$");

    readonly BindingList<Appointment> _all = new();
    readonly BindingList<Appointment> _view = new();
    readonly BindingSource _bs = new();
    readonly ErrorProvider _ep = new() { BlinkStyle = ErrorBlinkStyle.NeverBlink };

    readonly TextBox txtId = new(), txtName = new(), txtPhone = new(), txtReason = new(), txtSearch = new();
    readonly DateTimePicker dtp = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy HH:mm" };
    readonly ComboBox cboDoctor = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly ComboBox cboStatus = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly DateTimePicker dtpFilter = new() { Format = DateTimePickerFormat.Short, ShowCheckBox = true, Width = 130 };
    readonly ComboBox cboFilterStatus = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly DataGridView grid = new();
    readonly ToolStripStatusLabel lblStatus = new();

    Appointment _current;
    bool _suspend;

    public MainForm()
    {
        Text = "Clinic Appointment Manager";
        Size = new Size(1000, 680);
        MinimumSize = new Size(820, 560);
        StartPosition = FormStartPosition.CenterScreen;

        cboDoctor.Items.AddRange(Doctors);
        cboStatus.Items.AddRange(Statuses);
        cboFilterStatus.Items.Add("Tất cả");
        cboFilterStatus.Items.AddRange(Statuses);
        cboFilterStatus.SelectedIndex = 0;
        dtpFilter.Checked = false;

        BuildLayout();
        SeedData();

        _bs.DataSource = _view;
        grid.DataSource = _bs;

        grid.SelectionChanged += (s, e) => LoadSelected();
        txtSearch.TextChanged += (s, e) => ApplyFilter();
        dtpFilter.ValueChanged += (s, e) => ApplyFilter();
        cboFilterStatus.SelectedIndexChanged += (s, e) => ApplyFilter();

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
        AddField(input, "Mã lịch hẹn:", txtId, 0, 0);
        AddField(input, "Họ tên bệnh nhân:", txtName, 2, 0);
        AddField(input, "Số điện thoại:", txtPhone, 0, 1);
        AddField(input, "Ngày giờ hẹn:", dtp, 2, 1);
        AddField(input, "Bác sĩ:", cboDoctor, 0, 2);
        AddField(input, "Trạng thái:", cboStatus, 2, 2);
        AddField(input, "Lý do khám:", txtReason, 0, 3, 3);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        btns.Controls.AddRange(new Control[]
        {
            Btn("Thêm", (s, e) => AddItem()),
            Btn("Cập nhật", (s, e) => UpdateItem()),
            Btn("Xóa", (s, e) => DeleteItem()),
            Btn("Làm mới", (s, e) => ClearForm()),
        });

        txtSearch.Width = 200;
        var filter = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        filter.Controls.AddRange(new Control[]
        {
            Lbl("Tìm (tên/SĐT):"), txtSearch,
            Lbl("Ngày hẹn:"), dtpFilter,
            Lbl("Trạng thái:"), cboFilterStatus,
            Btn("Xóa lọc", (s, e) => { txtSearch.Clear(); dtpFilter.Checked = false; cboFilterStatus.SelectedIndex = 0; }),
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
        grid.Columns.Add(Col("Mã", "Id", 60));
        grid.Columns.Add(Col("Bệnh nhân", "PatientName", 120));
        grid.Columns.Add(Col("SĐT", "Phone", 90));
        var cTime = Col("Ngày giờ hẹn", "Time", 100);
        cTime.DefaultCellStyle.Format = "dd/MM/yyyy HH:mm";
        grid.Columns.Add(cTime);
        grid.Columns.Add(Col("Bác sĩ", "Doctor", 120));
        grid.Columns.Add(Col("Lý do khám", "Reason", 150));
        grid.Columns.Add(Col("Trạng thái", "Status", 80));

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

    static DataGridViewTextBoxColumn Col(string header, string prop, float weight) =>
        new() { HeaderText = header, DataPropertyName = prop, FillWeight = weight };

    // ---------- Data ----------
    void SeedData()
    {
        var d = DateTime.Today.AddDays(1);
        _all.Add(new Appointment { Id = "LH001", PatientName = "Nguyễn Văn Nam", Phone = "0912345678", Time = d.AddHours(8), Doctor = Doctors[0], Reason = "Khám tổng quát", Status = "Chờ khám" });
        _all.Add(new Appointment { Id = "LH002", PatientName = "Trần Thị Hoa", Phone = "0987654321", Time = d.AddHours(9.5), Doctor = Doctors[1], Reason = "Đau đầu kéo dài", Status = "Đang khám" });
        _all.Add(new Appointment { Id = "LH003", PatientName = "Lê Quang Huy", Phone = "0903123456", Time = d.AddHours(14), Doctor = Doctors[2], Reason = "Tái khám tim mạch", Status = "Chờ khám" });
        _all.Add(new Appointment { Id = "LH004", PatientName = "Phạm Thu Trang", Phone = "0368112233", Time = d.AddDays(1).AddHours(10), Doctor = Doctors[3], Reason = "Khám da liễu", Status = "Hoàn tất" });
    }

    void ApplyFilter()
    {
        string kw = txtSearch.Text.Trim();
        IEnumerable<Appointment> q = _all;
        if (kw.Length > 0)
            q = q.Where(a => a.PatientName.Contains(kw, StringComparison.CurrentCultureIgnoreCase) || a.Phone.Contains(kw));
        if (dtpFilter.Checked)
            q = q.Where(a => a.Time.Date == dtpFilter.Value.Date);
        if (cboFilterStatus.SelectedIndex > 0)
            q = q.Where(a => a.Status == (string)cboFilterStatus.SelectedItem);
        var list = q.OrderBy(a => a.Time).ToList();

        _suspend = true;
        _view.RaiseListChangedEvents = false;
        _view.Clear();
        foreach (var a in list) _view.Add(a);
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

        lblStatus.Text = $"Số lịch hẹn: {_view.Count} (tổng {_all.Count})";
    }

    void LoadSelected()
    {
        if (_suspend || grid.SelectedRows.Count == 0) return;
        if (grid.SelectedRows[0].DataBoundItem is not Appointment a) return;
        _current = a;
        _ep.Clear();
        txtId.Text = a.Id;
        txtName.Text = a.PatientName;
        txtPhone.Text = a.Phone;
        dtp.Value = a.Time;
        cboDoctor.SelectedItem = a.Doctor;
        txtReason.Text = a.Reason;
        cboStatus.SelectedItem = a.Status;
    }

    void ClearForm()
    {
        _current = null;
        _ep.Clear();
        txtId.Clear(); txtName.Clear(); txtPhone.Clear(); txtReason.Clear();
        dtp.Value = Trunc(DateTime.Now.AddHours(1));
        cboDoctor.SelectedIndex = 0;
        cboStatus.SelectedIndex = 0;
        grid.ClearSelection();
        txtId.Focus();
    }

    static DateTime Trunc(DateTime d) => new(d.Year, d.Month, d.Day, d.Hour, d.Minute, 0);

    void Fill(Appointment a)
    {
        a.Id = txtId.Text.Trim();
        a.PatientName = txtName.Text.Trim();
        a.Phone = txtPhone.Text.Trim();
        a.Time = Trunc(dtp.Value);
        a.Doctor = (string)cboDoctor.SelectedItem;
        a.Reason = txtReason.Text.Trim();
        a.Status = (string)cboStatus.SelectedItem;
    }

    // ---------- Validation ----------
    bool ValidateForm(Appointment current)
    {
        _ep.Clear();
        bool ok = true;
        void Err(Control c, string msg) { _ep.SetError(c, msg); ok = false; }

        string id = txtId.Text.Trim();
        if (id == "") Err(txtId, "Bắt buộc nhập mã lịch hẹn");
        else if (_all.Any(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase) && !ReferenceEquals(a, current)))
            Err(txtId, "Mã lịch hẹn đã tồn tại");

        if (txtName.Text.Trim() == "") Err(txtName, "Bắt buộc nhập họ tên bệnh nhân");

        string phone = txtPhone.Text.Trim();
        if (phone == "") Err(txtPhone, "Bắt buộc nhập số điện thoại");
        else if (!PhoneRx.IsMatch(phone)) Err(txtPhone, "Số điện thoại không hợp lệ (VD: 0912345678 hoặc +84912345678)");

        // Cho phép giữ nguyên ngày cũ khi cập nhật (VD: chỉ đổi trạng thái lịch đã qua)
        var t = Trunc(dtp.Value);
        bool unchanged = current != null && t == current.Time;
        if (t < DateTime.Now && !unchanged) Err(dtp, "Ngày giờ hẹn không được nằm trong quá khứ");

        if (txtReason.Text.Trim() == "") Err(txtReason, "Bắt buộc nhập lý do khám");
        return ok;
    }

    // ---------- Actions ----------
    static bool Confirm(string msg) =>
        MessageBox.Show(msg, "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    void AddItem()
    {
        if (!ValidateForm(null)) return;
        if (!Confirm("Thêm lịch hẹn mới?")) return;
        var a = new Appointment();
        Fill(a);
        _all.Add(a);
        _current = a;
        ApplyFilter();
    }

    void UpdateItem()
    {
        if (_current == null) { MessageBox.Show("Hãy chọn một lịch hẹn trong danh sách."); return; }
        if (!ValidateForm(_current)) return;
        if (!Confirm("Cập nhật lịch hẹn này?")) return;
        Fill(_current);
        ApplyFilter();
    }

    void DeleteItem()
    {
        if (_current == null) { MessageBox.Show("Hãy chọn một lịch hẹn trong danh sách."); return; }
        if (!Confirm($"Xóa lịch hẹn {_current.Id}?")) return;
        _all.Remove(_current);
        _current = null;
        ApplyFilter();
        ClearForm();
    }

    // ---------- CSV ----------
    static string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

    void ExportCsv()
    {
        using var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"lich_hen_{DateTime.Now:yyyyMMdd_HHmm}.csv" };
        if (dlg.ShowDialog() != DialogResult.OK) return;
        var sb = new StringBuilder();
        sb.AppendLine("Mã lịch hẹn,Họ tên,Số điện thoại,Ngày giờ hẹn,Bác sĩ,Lý do khám,Trạng thái");
        foreach (var a in _view)
            sb.AppendLine(string.Join(",", new[] { a.Id, a.PatientName, a.Phone, a.Time.ToString("dd/MM/yyyy HH:mm"), a.Doctor, a.Reason, a.Status }.Select(Q)));
        try
        {
            File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
            MessageBox.Show($"Đã xuất {_view.Count} lịch hẹn.");
        }
        catch (IOException ex) { MessageBox.Show("Không ghi được file: " + ex.Message); }
    }
}
