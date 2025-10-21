// QLTV.GUI\frmBorrow.cs
using QLTV.BUS;
using QLTV.DAL.Entities;
using System;
using System.Linq;
using System.Windows.Forms;

namespace QLTV.GUI
{
    public partial class frmBorrow : Form
    {
        private readonly PhieuMuonBUS busPhieuMuon = new PhieuMuonBUS();
        private readonly ChiTietPhieuMuonBUS busChiTiet = new ChiTietPhieuMuonBUS();
        private readonly DocGiaBUS busDocGia = new DocGiaBUS();

        private int? _maPhieuDangChon = null;

        public frmBorrow()
        {
            InitializeComponent();
        }

        private void frmBorrow_Load(object sender, EventArgs e)
        {
            LoadPhieuMuonData();
            SetChiTietControlsEnabled(false);
            txtMaNV.ReadOnly = true;
            if (Program.CurrentUser != null)
            {
                txtMaNV.Text = Program.CurrentUser.TenDangNhap;
            }
            txtMaPhieu.ReadOnly = true;
            txtMaPM.ReadOnly = true;
        }

        #region Tab 1: Lập phiếu mượn
        private void LoadPhieuMuonData()
        {
            dgvPhieu.DataSource = busPhieuMuon.LayDanhSach();
            ConfigurePhieuMuonDGV();
        }

        private void ConfigurePhieuMuonDGV()
        {
            dgvPhieu.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvPhieu.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvPhieu.ReadOnly = true;
            dgvPhieu.MultiSelect = false;

            // Đảm bảo các cột tồn tại trước khi gán HeaderText
            if (dgvPhieu.Columns.Contains("MaPhieuMuon")) dgvPhieu.Columns["MaPhieuMuon"].HeaderText = "Mã Phiếu";
            if (dgvPhieu.Columns.Contains("MaDocGia")) dgvPhieu.Columns["MaDocGia"].HeaderText = "Mã ĐG";
            if (dgvPhieu.Columns.Contains("TenDangNhap")) dgvPhieu.Columns["TenDangNhap"].HeaderText = "Người Lập";
            if (dgvPhieu.Columns.Contains("NgayMuon")) dgvPhieu.Columns["NgayMuon"].DefaultCellStyle.Format = "dd/MM/yyyy";
            if (dgvPhieu.Columns.Contains("HanTra")) dgvPhieu.Columns["HanTra"].DefaultCellStyle.Format = "dd/MM/yyyy";
            if (dgvPhieu.Columns.Contains("TrangThai")) dgvPhieu.Columns["TrangThai"].HeaderText = "Trạng Thái";

            if (dgvPhieu.Columns.Contains("DocGia")) dgvPhieu.Columns["DocGia"].Visible = false;
            if (dgvPhieu.Columns.Contains("NguoiDung")) dgvPhieu.Columns["NguoiDung"].Visible = false;
            if (dgvPhieu.Columns.Contains("ChiTietPhieuMuon")) dgvPhieu.Columns["ChiTietPhieuMuon"].Visible = false;
        }

        private void dgvPhieu_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvPhieu.SelectedRows.Count > 0)
            {
                var selectedPhieu = dgvPhieu.SelectedRows[0].DataBoundItem as PhieuMuon;
                if (selectedPhieu != null)
                {
                    txtMaPhieu.Text = selectedPhieu.MaPhieuMuon.ToString();
                    txtMaDG.Text = selectedPhieu.MaDocGia;
                    txtMaNV.Text = selectedPhieu.TenDangNhap;

                    // Hiển thị các mã sách đang mượn (để người dùng dễ dàng theo dõi)
                    txtMS.Text = string.Join(", ", busChiTiet.LayTheoMaPhieu(selectedPhieu.MaPhieuMuon).Select(ct => ct.MaSach));

                    LoadChiTietData(selectedPhieu.MaPhieuMuon);
                    SetChiTietControlsEnabled(true);

                    // Lưu lại mã phiếu đang chọn
                    _maPhieuDangChon = selectedPhieu.MaPhieuMuon;
                }
            }
        }

        private void btnThemPhieuMuon_Click(object sender, EventArgs e)
        {
            // 1. Kiểm tra Mã độc giả
            if (string.IsNullOrWhiteSpace(txtMaDG.Text))
            {
                MessageBox.Show("Vui lòng nhập Mã độc giả.", "Thông báo");
                return;
            }

            if (busDocGia.LayTheoId(txtMaDG.Text.Trim()) == null)
            {
                MessageBox.Show("Mã độc giả không tồn tại!", "Lỗi");
                return;
            }

            // 2. Kiểm tra Mã sách — PHẢI CÓ MỚI ĐƯỢC TẠO PHIẾU
            if (string.IsNullOrWhiteSpace(txtMS.Text))
            {
                MessageBox.Show("Vui lòng nhập ít nhất một mã sách để tạo phiếu mượn.", "Thông báo");
                return;
            }

            var danhSachMaSach = txtMS.Text
                .Split(new char[] { ',', ';', ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => !string.IsNullOrEmpty(s))
                .ToList();

            if (danhSachMaSach.Count == 0)
            {
                MessageBox.Show("Không tìm thấy mã sách hợp lệ.", "Thông báo");
                return;
            }

            // Thêm giới hạn 3 cuốn/phiếu
            if (danhSachMaSach.Count > 3)
            {
                MessageBox.Show("Mỗi phiếu chỉ được mượn tối đa 3 cuốn sách.", "Thông báo");
                return;
            }

            try
            {
                // 3. Tạo phiếu mượn
                var phieuMoi = new PhieuMuon
                {
                    MaDocGia = txtMaDG.Text.Trim(),
                    TenDangNhap = Program.CurrentUser?.TenDangNhap,
                    NgayMuon = DateTime.Now.Date,
                    HanTra = DateTime.Now.Date.AddDays(14),
                    TrangThai = "Đang mượn"
                };

                var pmVuaThem = busPhieuMuon.Them(phieuMoi);

                if (pmVuaThem == null)
                {
                    throw new Exception("Không thể tạo phiếu mượn.");
                }

                // 4. Thêm từng sách vào chi tiết
                foreach (var maSach in danhSachMaSach)
                {
                    var chiTiet = new ChiTietPhieuMuon
                    {
                        MaPhieuMuon = pmVuaThem.MaPhieuMuon,
                        MaSach = maSach
                    };
                    busChiTiet.Them(chiTiet);
                }

                // 5. Hoàn tất và cập nhật DataGrid
                LoadPhieuMuonData(); // Cập nhật lại danh sách phiếu mượn
                MessageBox.Show("Tạo phiếu mượn thành công!", "Thông báo");

                // Xóa input để nhập tiếp
                txtMaDG.Clear();
                txtMS.Clear();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi khi tạo phiếu mượn: " + ex.Message, "Lỗi");
            }
        }
        #endregion

        #region Tab 2: Chi tiết mượn/trả
        private void LoadChiTietData(int maPhieu)
        {
            txtMaPM.Text = maPhieu.ToString();
            dgvBorrow.DataSource = busChiTiet.LayTheoMaPhieu(maPhieu);
            ConfigureChiTietDGV();
        }

        private void ConfigureChiTietDGV()
        {
            dgvBorrow.AutoGenerateColumns = false;
            dgvBorrow.Columns.Clear();

            // Cột Mã Sách
            dgvBorrow.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "MaSach",
                HeaderText = "Mã Sách",
                DataPropertyName = "MaSach"
            });
            
            // Cột Tên Sách đã bị xóa khỏi định nghĩa DataGridView

            // Cột Ngày Trả
            dgvBorrow.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "NgayTraThucTe",
                HeaderText = "Ngày Trả",
                DataPropertyName = "NgayTraThucTe",
                DefaultCellStyle = new DataGridViewCellStyle { Format = "dd/MM/yyyy" }
            });

            dgvBorrow.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        }

        private void dgvBorrow_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvBorrow.SelectedRows.Count > 0)
            {
                var selectedChiTiet = dgvBorrow.SelectedRows[0].DataBoundItem as ChiTietPhieuMuon;
                if (selectedChiTiet != null)
                {
                    txtMaSach.Text = selectedChiTiet.MaSach;
                    txtTinhTrang.Text = selectedChiTiet.GhiChu;

                    // Chỉ cho phép trả sách nếu sách đó chưa có ngày trả thực tế
                    btnTra.Enabled = selectedChiTiet.NgayTraThucTe == null;
                }
            }
        }

        private void btnThemSach_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtMaPM.Text) || string.IsNullOrWhiteSpace(txtMaSach.Text))
            {
                MessageBox.Show("Vui lòng nhập Mã sách để thêm vào phiếu.", "Thông báo");
                return;
            }

            try
            {
                // Kiểm tra giới hạn 3 cuốn/phiếu trước khi thêm
                int maPM = int.Parse(txtMaPM.Text);
                var soLuongSachTrongPhieu = busChiTiet.LayTheoMaPhieu(maPM).Count;

                if (soLuongSachTrongPhieu >= 3)
                {
                    MessageBox.Show($"Phiếu đã đủ {soLuongSachTrongPhieu} sách. Không thể thêm nữa.", "Thông báo");
                    return;
                }

                var chiTiet = new ChiTietPhieuMuon
                {
                    MaPhieuMuon = maPM,
                    MaSach = txtMaSach.Text.Trim(),
                    GhiChu = txtTinhTrang.Text
                };

                busChiTiet.Them(chiTiet);

                // Nếu phiếu đang là "Đã trả", thì đổi lại thành "Đang mượn" khi thêm sách
                var phieu = busPhieuMuon.LayDanhSach()
                    .FirstOrDefault(p => p.MaPhieuMuon == chiTiet.MaPhieuMuon);
                if (phieu != null && phieu.TrangThai == "Đã trả")
                {
                    busPhieuMuon.CapNhatTrangThai(phieu.MaPhieuMuon, "Đang mượn");
                }

                LoadChiTietData(chiTiet.MaPhieuMuon);
                LoadPhieuMuonData(); // Cập nhật trạng thái phiếu nếu có thay đổi

                // Chọn lại dòng phiếu vừa thêm sách
                if (_maPhieuDangChon.HasValue)
                {
                    for (int i = 0; i < dgvPhieu.Rows.Count; i++)
                    {
                        var rowPhieu = dgvPhieu.Rows[i].DataBoundItem as PhieuMuon;
                        if (rowPhieu != null && rowPhieu.MaPhieuMuon == _maPhieuDangChon.Value)
                        {
                            dgvPhieu.ClearSelection();
                            dgvPhieu.Rows[i].Selected = true;
                            break;
                        }
                    }
                }

                txtMaSach.Clear();
                txtTinhTrang.Clear();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi khi thêm sách: " + ex.Message, "Lỗi");
            }
        }

   
        private void btnTra_Click(object sender, EventArgs e)
        {
            if (dgvBorrow.SelectedRows.Count == 0)
            {
                MessageBox.Show("Vui lòng chọn sách để trả.", "Thông báo");
                return;
            }

            var selectedChiTiet = dgvBorrow.SelectedRows[0].DataBoundItem as ChiTietPhieuMuon;
            if (selectedChiTiet == null || selectedChiTiet.NgayTraThucTe != null)
            {
                MessageBox.Show("Sách này đã được trả trước đó.", "Thông báo");
                return;
            }

            string maSach = selectedChiTiet.MaSach;
            int maPM = int.Parse(txtMaPM.Text);

            if (MessageBox.Show($"Xác nhận trả sách '{maSach}'?", "Xác nhận", MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                try
                {
                    // Logic trả sách, giảm số lượng tồn, và cập nhật trạng thái phiếu (nếu hết sách)
                    // đã được xử lý trong busChiTiet.TraSach(maPM, maSach) ở tầng DAL
                    busChiTiet.TraSach(maPM, maSach);

                    MessageBox.Show("Trả sách thành công!", "Thông báo");

                    // 1. Tải lại dữ liệu chi tiết (để cập nhật ngày trả)
                    LoadChiTietData(maPM);

                    // 2. Cập nhật DataGridView Phiếu mượn (để cập nhật cột Trạng Thái nếu phiếu đã trả hết)
                    LoadPhieuMuonData();

                    // 3. Chọn lại dòng phiếu vừa trả
                    if (_maPhieuDangChon.HasValue)
                    {
                        for (int i = 0; i < dgvPhieu.Rows.Count; i++)
                        {
                            var rowPhieu = dgvPhieu.Rows[i].DataBoundItem as PhieuMuon;
                            if (rowPhieu != null && rowPhieu.MaPhieuMuon == _maPhieuDangChon.Value)
                            {
                                dgvPhieu.ClearSelection();
                                dgvPhieu.Rows[i].Selected = true;
                                break;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Lỗi khi trả sách: " + ex.Message, "Lỗi");
                }
            }
        }

        private void SetChiTietControlsEnabled(bool isEnabled)
        {
            groupBox5.Enabled = isEnabled;
        }
        #endregion

        private void btnThoat_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}