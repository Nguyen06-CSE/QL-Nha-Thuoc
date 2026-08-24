using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using QuanLyKhachHang.Models;
using QuanLyKhachHang.Services;
using QuanLyKhachHang.Views;

namespace QuanLyKhachHang.Views
{
    public class TrangChuView : UserControl
    {
        private readonly DataService _data;
        // Callback: param 1 là tabIndex (1: Khách hàng, 2: Đơn hàng), param 2 là maKH (nếu có)
        private readonly Action<int, string?>? _moTabAction;

        // Biến lưu trữ index thời gian đang chọn (0: Tất cả, 1: Hôm nay, 2: Tuần này, 3: Tháng này, 4: Năm nay)
        private int _thoiGianLocIndex = 2; 

        private readonly TextBlock _txtTongKhach = new();
        private readonly TextBlock _txtTongDon = new();
        private readonly TextBlock _txtTongDoanhThu = new();
        private readonly TextBlock _txtTongDiem = new();

        // Khung tạo các ô thống kê gọn nhẹ
        private Border TaoTheNho(string tieuDe, TextBlock txtGiaTri)
        {
            var lblTieuDe = new TextBlock
            {
                Text = tieuDe,
                Foreground = new SolidColorBrush(Color.Parse("#7A8699")), // Xám trung tính
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 8)
            };

            txtGiaTri.FontSize = 24;
            txtGiaTri.FontWeight = FontWeight.Bold;
            txtGiaTri.Foreground = new SolidColorBrush(Color.Parse("#2B3547"));

            var stack = new StackPanel { Children = { lblTieuDe, txtGiaTri } };

            return new Border
            {
                Width = 280,
                Padding = new Thickness(20),
                Margin = new Thickness(0, 0, 15, 15),
                Background = Brushes.White,
                CornerRadius = new CornerRadius(16),
                BorderBrush = new SolidColorBrush(Color.Parse("#E8ECF3")),
                BorderThickness = new Thickness(1),
                Child = stack
            };
        }

        // ---- Khung "Tạo hoá đơn nhanh": tìm khách hàng theo SĐT kiểu real-time ----
        private readonly TextBox _txtTimSdt = new() { Width = 220, Watermark = "Nhập số điện thoại..." };
        private readonly TextBlock _lblThongBao = new() { FontSize = 12, IsVisible = false };
        private readonly ListBox _lbGoiY = new()
        {
            IsVisible = false,
            MaxHeight = 180,
            Width = 420,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        private readonly Button _btnThemKhach = new()
        {
            Content = "➕ Thêm khách hàng",
            Background = new SolidColorBrush(Color.Parse("#5B8EF2")),
            Foreground = Brushes.White,
            IsVisible = false
        };
        private readonly Button _btnTaoHoaDon = new()
        {
            Content = "🧾 Tạo hoá đơn",
            Background = new SolidColorBrush(Color.Parse("#4CAF7D")),
            Foreground = Brushes.White,
            IsVisible = false
        };

        private KhachHang? _khachHangTimThay;

        public TrangChuView(DataService data, Action<int, string?>? moTabAction = null)
        {
            _data = data;
            _moTabAction = moTabAction;

            var goc = new StackPanel { Spacing = 16, Margin = new Thickness(10) };

            // ================= 1. BỘ LỌC VÀ THỂ THỐNG KÊ =================
            var hangTieuDe = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 15 };
            hangTieuDe.Children.Add(new TextBlock
            {
                Text = "Tổng quan hệ thống",
                FontSize = 18,
                FontWeight = FontWeight.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });

            // Giao diện chọn thời gian bằng RadioButton
            var panelLocThoiGian = new StackPanel 
            { 
                Orientation = Orientation.Horizontal, 
                Spacing = 15,
                Margin = new Thickness(30, 0, 0, 0), // Tạo khoảng cách với tiêu đề
                VerticalAlignment = VerticalAlignment.Center 
            };

            panelLocThoiGian.Children.Add(new TextBlock
            {
                Text = "Xem giao dịch theo:",
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.Parse("#5c6b89"))
            });

            string[] cacMocThoiGian = { "Tất cả", "Hôm nay", "Tuần này", "Tháng này", "Năm nay" };
            for (int i = 0; i < cacMocThoiGian.Length; i++)
            {
                var rdo = new RadioButton
                {
                    Content = cacMocThoiGian[i],
                    GroupName = "BoLocThoiGian",
                    IsChecked = (i == 2), // Mặc định chọn "Tuần này" (Index 2)
                    VerticalAlignment = VerticalAlignment.Center
                };

                int currentIndex = i;
                rdo.IsCheckedChanged += (s, e) =>
                {
                    if (rdo.IsChecked == true)
                    {
                        _thoiGianLocIndex = currentIndex;
                        CapNhatThongKe();
                    }
                };

                panelLocThoiGian.Children.Add(rdo);
            }

            hangTieuDe.Children.Add(panelLocThoiGian);
            goc.Children.Add(hangTieuDe);

            // Gắn giao diện 4 thẻ thống kê
            var hangThe = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 20, 0, 0) };

            hangThe.Children.Add(TaoTheNho("Tổng doanh thu", _txtTongDoanhThu));
            hangThe.Children.Add(TaoTheNho("Tổng hóa đơn", _txtTongDon));
            hangThe.Children.Add(TaoTheNho("Tổng điểm tích lũy", _txtTongDiem));
            hangThe.Children.Add(TaoTheNho("Tổng khách hàng", _txtTongKhach));

            goc.Children.Add(hangThe);

            // ================= 2. KHUNG TẠO HÓA ĐƠN NHANH / TÌM SĐT =================
            var khungNhanh = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(16),
                Margin = new Thickness(0, 10, 0, 0),
                BorderBrush = Brushes.LightGray,
                BorderThickness = new Thickness(1)
            };

            var panelNhanh = new StackPanel { Spacing = 10 };
            panelNhanh.Children.Add(new TextBlock { Text = "Tạo hoá đơn nhanh", FontWeight = FontWeight.Bold, FontSize = 15 });

            var hangNhap = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
            hangNhap.Children.Add(new TextBlock { Text = "Số điện thoại:", VerticalAlignment = VerticalAlignment.Center });
            hangNhap.Children.Add(_txtTimSdt);
            hangNhap.Children.Add(_btnThemKhach);
            hangNhap.Children.Add(_btnTaoHoaDon);

            // Hiển thị mỗi dòng gợi ý dạng "Mã KH - Họ tên - SĐT - Điểm"
            _lbGoiY.ItemTemplate = new FuncDataTemplate<KhachHang>((kh, ns) =>
                new TextBlock
                {
                    Text = kh == null ? string.Empty : $"{kh.MaKH}  •  {kh.HoTen}  •  {kh.SoDienThoai}  ({kh.DiemTichLuy} điểm)",
                    Padding = new Thickness(8, 6, 8, 6)
                });

            _txtTimSdt.TextChanged += TxtTimSdt_TextChanged;
            _lbGoiY.SelectionChanged += LbGoiY_SelectionChanged;
            _lbGoiY.DoubleTapped += LbGoiY_DoubleTapped;
            _btnThemKhach.Click += BtnThemKhach_Click;
            _btnTaoHoaDon.Click += BtnTaoHoaDon_Click;

            panelNhanh.Children.Add(hangNhap);
            panelNhanh.Children.Add(_lblThongBao);
            panelNhanh.Children.Add(_lbGoiY);

            khungNhanh.Child = panelNhanh;
            goc.Children.Add(khungNhanh);

            //====================================== 3. KHUNG DASHBOARD BỔ SUNG (TÙY CHỌN) ======================================
            var khungChua2BieuDo = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*, *"),
                Margin = new Thickness(0, 10, 0, 0)
            };

            // 1. Biểu đồ đường doanh thu
            var bieuDoLine = new BieuDoDoanhThuLineView(_data);
            Grid.SetColumn(bieuDoLine, 0);
            bieuDoLine.Margin = new Thickness(0, 0, 5, 0);
            khungChua2BieuDo.Children.Add(bieuDoLine);

            // 2. Biểu đồ tròn doanh thu
            var bieuDoTron = new BieuDoTron(_data);
            Grid.SetColumn(bieuDoTron, 1);
            bieuDoTron.Margin = new Thickness(5, 0, 0, 0);
            khungChua2BieuDo.Children.Add(bieuDoTron);

            goc.Children.Add(khungChua2BieuDo);

            var ghiChuView = new GhiChuView(_data);
            var khungDanhSach = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(16),
                Margin = new Thickness(0, 10, 0, 0),
                BorderBrush = Brushes.LightGray,
                BorderThickness = new Thickness(1)
            };
            khungDanhSach.Child = ghiChuView;

            goc.Children.Add(khungDanhSach);

            Content = goc;
            CapNhatThongKe();
        }

        private void CapNhatThongKe()
        {
            DateTime ngayHienTai = DateTime.Now;

            var donHangLoc = _data.DanhSachDonHang.AsEnumerable();

            // Sử dụng _thoiGianLocIndex thay vì _cboThoiGian.SelectedIndex
            switch (_thoiGianLocIndex)
            {
                case 1: // Hôm nay
                    {
                        DateTime dauNgay = ngayHienTai.Date;
                        DateTime dauNgayMai = dauNgay.AddDays(1);

                        donHangLoc = donHangLoc.Where(d =>
                            d.NgayTao >= dauNgay &&
                            d.NgayTao < dauNgayMai
                        );
                        break;
                    }
                case 2: // Tuần này: Thứ 2 -> Chủ nhật
                    {
                        int soNgayTuThuHai = ((int)ngayHienTai.DayOfWeek + 6) % 7;
                        DateTime dauTuan = ngayHienTai.Date.AddDays(-soNgayTuThuHai);
                        DateTime dauTuanSau = dauTuan.AddDays(7);

                        donHangLoc = donHangLoc.Where(d =>
                            d.NgayTao >= dauTuan &&
                            d.NgayTao < dauTuanSau
                        );
                        break;
                    }
                case 3: // Tháng này
                    {
                        DateTime dauThang = new DateTime(ngayHienTai.Year, ngayHienTai.Month, 1);
                        DateTime dauThangSau = dauThang.AddMonths(1);

                        donHangLoc = donHangLoc.Where(d =>
                            d.NgayTao >= dauThang &&
                            d.NgayTao < dauThangSau
                        );
                        break;
                    }
                case 4: // Năm nay
                    {
                        DateTime dauNam = new DateTime(ngayHienTai.Year, 1, 1);
                        DateTime dauNamSau = dauNam.AddYears(1);

                        donHangLoc = donHangLoc.Where(d =>
                            d.NgayTao >= dauNam &&
                            d.NgayTao < dauNamSau
                        );
                        break;
                    }
                case 0: // Tất cả
                default:
                    break;
            }

            var danhSachDon = donHangLoc.ToList();

            _txtTongDoanhThu.Text = $"{danhSachDon.Sum(d => d.ThanhTien):N0} đ";
            _txtTongDon.Text = danhSachDon.Count.ToString("N0");
            _txtTongDiem.Text = danhSachDon.Sum(d => d.DiemCong).ToString("N0");

            if (_thoiGianLocIndex == 0)
            {
                _txtTongKhach.Text = _data.DanhSachKhachHang.Count.ToString("N0");
            }
            else
            {
                _txtTongKhach.Text = danhSachDon.Select(d => d.MaKH).Distinct().Count().ToString("N0");
            }
        }

        private void TxtTimSdt_TextChanged(object? sender, TextChangedEventArgs e)
        {
            string chuoiTim = _txtTimSdt.Text?.Trim() ?? string.Empty;
            _khachHangTimThay = null;
            _btnTaoHoaDon.IsVisible = false;

            if (chuoiTim.Length == 0)
            {
                _lbGoiY.IsVisible = false;
                _lbGoiY.ItemsSource = null;
                _lblThongBao.IsVisible = false;
                _btnThemKhach.IsVisible = false;
                return;
            }

            var ketQua = _data.TimKhachHangTheoSoDienThoai(chuoiTim);

            if (ketQua.Count == 0)
            {
                _lbGoiY.IsVisible = false;
                _lbGoiY.ItemsSource = null;

                _lblThongBao.Foreground = Brushes.Red;
                _lblThongBao.Text = "⚠️ Chưa có khách hàng nào khớp số này, hãy đăng ký";
                _lblThongBao.IsVisible = true;
                _btnThemKhach.IsVisible = true;
            }
            else
            {
                _lblThongBao.Foreground = Brushes.Green;
                _lblThongBao.Text = $"✓ Tìm thấy {ketQua.Count} khách hàng khớp \"{chuoiTim}\" — chọn 1 người bên dưới:";
                _lblThongBao.IsVisible = true;
                _btnThemKhach.IsVisible = false;

                _lbGoiY.ItemsSource = ketQua;
                _lbGoiY.IsVisible = true;
            }
        }

        private void LbGoiY_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            _khachHangTimThay = _lbGoiY.SelectedItem as KhachHang;

            if (_khachHangTimThay != null)
            {
                _lblThongBao.Foreground = Brushes.Green;
                _lblThongBao.Text = $"✓ Đã chọn: {_khachHangTimThay.HoTen} - {_khachHangTimThay.SoDienThoai}";
                _lblThongBao.IsVisible = true;
                _btnTaoHoaDon.IsVisible = true;
            }
            else
            {
                _btnTaoHoaDon.IsVisible = false;
            }
        }

        private void LbGoiY_DoubleTapped(object? sender, TappedEventArgs e)
        {
            if (_lbGoiY.SelectedItem is KhachHang kh)
            {
                _khachHangTimThay = kh;
                _moTabAction?.Invoke(2, kh.MaKH);
            }
        }

        private async void BtnThemKhach_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            string sdtHienTai = _txtTimSdt.Text?.Trim() ?? "";
            var cuaSo = new KhachHangEditWindow(_data.TaoMaKhachHangMoi(), sdtMacDinh: sdtHienTai);
            if (TopLevel.GetTopLevel(this) is Window parentWindow)
            {
                await cuaSo.ShowDialog(parentWindow);
            }
            else
            {
                cuaSo.Show();
            }

            if (cuaSo.KetQua != null)
            {
                _data.ThemKhachHang(cuaSo.KetQua);
                CapNhatThongKe();
                _txtTimSdt.Text = cuaSo.KetQua.SoDienThoai;
                _moTabAction?.Invoke(1, null); 
            }
        }

        private void BtnTaoHoaDon_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (_khachHangTimThay != null)
            {
                _moTabAction?.Invoke(2, _khachHangTimThay.MaKH);
            }
        }
    }
}