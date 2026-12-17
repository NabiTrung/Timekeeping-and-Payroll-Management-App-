using System;
using System.Linq;
using System.Windows.Forms;
using QuanLyChamCong.Services;

namespace QuanLyChamCong.UI
{
    internal static partial class UitLayout
    {
        internal static Panel Period(out ComboBox month, out ComboBox year)
        {
            var (m, y) = PayrollCalculator.GetCurrentPayrollPeriod(DateTime.Today);
            month = Choices(Enumerable.Range(1, 12).Cast<object>().ToArray());
            year = Choices(Enumerable.Range(DateTime.Today.Year - 2, 4).Cast<object>().ToArray());
            month.SelectedItem = m;
            year.SelectedItem = y;
            return Row(8, (Caption("Tháng"), 48), (Framed(month, "Tháng"), 78),
                (Caption("Năm"), 36), (Framed(year, "Năm"), -1));
        }
    }
}
