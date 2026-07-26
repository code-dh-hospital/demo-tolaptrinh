using System.Collections.Generic;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.Domain.Services;
using DevExpress.XtraGrid.Views.Grid;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.WinForms.Services
{
    // Gom giá trị từ grid động về CsPhieuChamSocModel (build JSON payload khi lưu).
    // Logic chuyển đổi ô -> JToken được ủy quyền cho ValueTokenMapper (Domain, thuần, test được).
    public sealed class GridPayloadMapper
    {
        private readonly ValueTokenMapper _tokenMapper;

        public GridPayloadMapper(DemoDataContext ctx)
        {
            // DemoDataContext implement IGiaTriCatalog.
            _tokenMapper = new ValueTokenMapper(ctx);
        }

        // Cập nhật cot[].giatri từ display value trong grid.
        // Display trong grid với DM đã là mã (LookUp lưu ValueMember) hoặc chuỗi checked "CHAO,SUA".
        public CsPhieuChamSocModel BuildModel(CsPhieuChamSocModel current, GridView view, IList<ChiTieuModel> rows)
        {
            for (var colIndex = 0; colIndex < current.Cot.Count; colIndex++)
            {
                var cot = current.Cot[colIndex];
                var giatri = new JObject();
                var field = DynamicGridBuilder.ColName(colIndex);

                for (var r = 0; r < view.RowCount; r++)
                {
                    var maso = System.Convert.ToString(view.GetRowCellValue(r, DynamicGridBuilder.ColMaso));
                    if (string.IsNullOrEmpty(maso))
                    {
                        continue;
                    }
                    ChiTieuModel ct = null;
                    for (var k = 0; k < rows.Count; k++)
                    {
                        if (rows[k].Maso == maso) { ct = rows[k]; break; }
                    }
                    if (ct == null)
                    {
                        continue;
                    }
                    var raw = view.GetRowCellValue(r, field);
                    var token = _tokenMapper.ToToken(ct, raw);
                    if (token != null)
                    {
                        giatri[ct.Maso] = token;
                    }
                }
                cot.Giatri = giatri;
            }
            return current;
        }
    }
}
