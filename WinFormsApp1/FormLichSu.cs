using ClosedXML.Excel;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WinForms;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;
namespace QuanLyChamCong
{
    public partial class FormLichSu : Form
    {
        [System.ComponentModel.DesignerSerializationVisibility(
    System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string MaNV { get; set; }
        [System.ComponentModel.DesignerSerializationVisibility(
    System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string SessionToken { get; set; } = "";

        public FormLichSu()
        {
            InitializeComponent();
            TaoBieuDo();
        }

        public FormLichSu(string maNV, string sessionToken)
        {
            InitializeComponent();

            MaNV = maNV;
            SessionToken = sessionToken;

            TaoBieuDo();
        }

        private void btnTaiLichSu_Click(object sender, EventArgs e)
        {
            try
            {
                Request request = new Request
                {
                    RequestId = Guid.NewGuid().ToString(),
                    Action = "HISTORY",
                    Data = new
                    {
                        sessionToken = SessionToken
                    }
                };

                Response response = TcpJsonClient.Send(request);

                if (!response.Success)
                {
                    MessageBox.Show(response.Message);
                    return;
                }

                DataTable dt = new DataTable();
                dt.Columns.Add("Ngày chấm công");
                dt.Columns.Add("Giờ vào");
                dt.Columns.Add("Giờ ra");
                dt.Columns.Add("Mã ca");
                dt.Columns.Add("Tên ca");
                dt.Columns.Add("Trạng thái");

                if (response.Data.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    foreach (System.Text.Json.JsonElement row in response.Data.EnumerateArray())
                    {
                        dt.Rows.Add(
                            row.GetProperty("ngayChamCong").ToString(),
                            row.GetProperty("gioVao").ToString(),
                            row.GetProperty("gioRa").ToString(),
                            row.GetProperty("maCa").ToString(),
                            row.GetProperty("tenCa").ToString(),
                            row.GetProperty("trangThai").ToString()
                        );
                    }
                }

                dgvLichSu.DataSource = dt;

                CapNhatBieuDo(dt);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi kết nối Server: " + ex.Message);
            }
        }

        private void btnDong_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void btnTaiLichSu_Click_1(object sender, EventArgs e)
        {
            btnTaiLichSu_Click(sender, e);
        }

        private void btnDong_Click_1(object sender, EventArgs e)
        {
            this.Close();
        }

        private void FormLichSu_Load(object sender, EventArgs e)
        {

        }

        private void btnXuatExcel_Click(object sender, EventArgs e)
        {
            if (dgvLichSu.Rows.Count == 0 ||
            (dgvLichSu.Rows.Count == 1 &&
            dgvLichSu.Rows[0].IsNewRow))
            {
                MessageBox.Show("Không có dữ liệu để xuất Excel!");
                return;
            }

            using (SaveFileDialog saveFileDialog = new SaveFileDialog())
            {
                saveFileDialog.Filter = "Excel Workbook (*.xlsx)|*.xlsx";
                saveFileDialog.FileName = "LichSuChamCong_" + MaNV + ".xlsx";

                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        using (XLWorkbook workbook = new XLWorkbook())
                        {
                            var worksheet = workbook.Worksheets.Add("Lịch sử chấm công");

                            worksheet.Cell(1, 1).Value = "LỊCH SỬ CHẤM CÔNG";
                            worksheet.Range(1, 1, 1, 6).Merge();
                            worksheet.Cell(1, 1).Style.Font.Bold = true;
                            worksheet.Cell(1, 1).Style.Font.FontSize = 16;
                            worksheet.Cell(1, 1).Style.Alignment.Horizontal =
                                XLAlignmentHorizontalValues.Center;

                            worksheet.Cell(2, 1).Value = "Mã nhân viên:";
                            worksheet.Cell(2, 2).Value = MaNV;

                            for (int col = 0; col < dgvLichSu.Columns.Count; col++)
                            {
                                worksheet.Cell(4, col + 1).Value =
                                    dgvLichSu.Columns[col].HeaderText;
                            }

                            int rowExcel = 5;

                            foreach (DataGridViewRow row in dgvLichSu.Rows)
                            {
                                if (row.IsNewRow)
                                    continue;

                                for (int col = 0; col < dgvLichSu.Columns.Count; col++)
                                {
                                    worksheet.Cell(rowExcel, col + 1).Value =
                                        row.Cells[col].Value?.ToString() ?? "";
                                }

                                rowExcel++;
                            }

                            var header = worksheet.Range(
                                4, 1, 4, dgvLichSu.Columns.Count);

                            header.Style.Font.Bold = true;
                            header.Style.Fill.BackgroundColor =
                                XLColor.LightBlue;
                            header.Style.Alignment.Horizontal =
                                XLAlignmentHorizontalValues.Center;

                            worksheet.Columns().AdjustToContents();
                            worksheet.RangeUsed().Style.Border
                                .OutsideBorder = XLBorderStyleValues.Thin;

                            workbook.SaveAs(saveFileDialog.FileName);
                        }

                        MessageBox.Show("Xuất Excel thành công!");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Lỗi xuất Excel: " + ex.Message);
                    }
                }
            }
        }

        private CartesianChart chartChamCong;

        private void TaoBieuDo()
        {
            chartChamCong = new CartesianChart
            {
                Location = new Point(680, 59),
                Size = new Size(400, 300),

                Series = new ISeries[]
                {
                    new ColumnSeries<int>
                    {
                        Name = "Số ngày",
                        Values = new int[] { 0, 0 }
                    }
                },

                XAxes = new[]
                {
                    new Axis
                    {
                        Labels = new[]
                        {
                            "Đúng giờ",
                            "Đi muộn"
                        }
                    }
                }
            };

            this.Controls.Add(chartChamCong);
            chartChamCong.BringToFront();
        }

        private void CapNhatBieuDo(DataTable dt)
        {
            int dungGio = 0;
            int diMuon = 0;

            DateTime thangHienTai = DateTime.Now;

            foreach (DataRow row in dt.Rows)
            {
                DateTime ngayChamCong;

                if (!DateTime.TryParse(
                    row["Ngày chấm công"].ToString(),
                    out ngayChamCong))
                    continue;

                // Chỉ thống kê tháng hiện tại
                if (ngayChamCong.Month != thangHienTai.Month ||
                    ngayChamCong.Year != thangHienTai.Year)
                    continue;

                string trangThai = row["Trạng thái"].ToString();

                if (trangThai == "DungGio")
                    dungGio++;
                else if (trangThai == "DiMuon")
                    diMuon++;
            }

            chartChamCong.Series = new ISeries[]
            {
                new ColumnSeries<int>
                {
                    Name = "Số ngày",
                    Values = new int[]
                    {
                        dungGio,
                        diMuon
                    },
                    DataLabelsPaint = new SolidColorPaint(SKColors.Black),
                    DataLabelsSize = 16
                }
            };

            chartChamCong.XAxes = new[]
            {
                new Axis
                {
                    Labels = new[]
                    {
                        "Đúng giờ",
                        "Đi muộn"
                    }
                }
            };
        }
    }
}