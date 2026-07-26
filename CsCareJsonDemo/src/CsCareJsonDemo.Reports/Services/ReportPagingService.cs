using System;
using System.Collections.Generic;
using System.Linq;
using CsCareJsonDemo.Domain.Models;

namespace CsCareJsonDemo.Reports.Services
{
    // 1 tờ in runtime = 1 ngày, tối đa socot_in cột.
    public class ReportPageModel
    {
        public int RuntimePageNumber { get; set; }
        public DateTime Ngay { get; set; }
        public List<CsCotThoiDiemModel> Cot { get; set; }
        public CsPhieuChamSocModel Phieu { get; set; }

        public ReportPageModel()
        {
            Cot = new List<CsCotThoiDiemModel>();
        }
    }

    // Tự tách tờ: group theo ngày rồi chunk theo socot_in.
    // KHÔNG lưu toso vào model/JSON; số tờ chỉ tồn tại runtime.
    public sealed class ReportPagingService
    {
        public IList<ReportPageModel> SplitByDayAndColumn(CsPhieuChamSocModel phieu, int socotIn)
        {
            if (socotIn <= 0)
            {
                socotIn = 1;
            }
            var result = new List<ReportPageModel>();
            var sorted = phieu.Cot
                .OrderBy(x => x.NgayDate().Date)
                .ThenBy(x => x.GioTime())
                .ThenBy(x => x.Thutu)
                .ToList();

            var pageNo = 1;
            foreach (var day in sorted.GroupBy(x => x.NgayDate().Date))
            {
                var cols = day.ToList();
                for (var i = 0; i < cols.Count; i += socotIn)
                {
                    result.Add(new ReportPageModel
                    {
                        RuntimePageNumber = pageNo++,
                        Ngay = day.Key,
                        Cot = cols.Skip(i).Take(socotIn).ToList(),
                        Phieu = phieu
                    });
                }
            }
            return result;
        }
    }
}
