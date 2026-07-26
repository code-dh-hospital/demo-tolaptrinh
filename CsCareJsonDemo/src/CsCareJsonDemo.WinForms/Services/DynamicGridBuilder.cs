using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.WinForms.Editors;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.WinForms.Services
{
    // Dựng grid động: dòng = chỉ tiêu, cột cố định (Nhóm/Chỉ tiêu/Đơn vị) + cột động C1..Cn.
    public sealed class DynamicGridBuilder
    {
        public const string ColMaso = "__maso";
        public const string ColNhom = "__nhom";
        public const string ColChiTieu = "__chitieu";
        public const string ColDonVi = "__donvi";

        private readonly DemoDataContext _ctx;
        private readonly DemoEditorFactory _editors;

        // Map row handle/maso -> chỉ tiêu để CustomRowCellEdit tra cứu editor.
        private readonly Dictionary<string, ChiTieuModel> _chiTieuByMaso;
        private List<ChiTieuModel> _rows;

        public DynamicGridBuilder(DemoDataContext ctx, DemoEditorFactory editors)
        {
            _ctx = ctx;
            _editors = editors;
            _chiTieuByMaso = new Dictionary<string, ChiTieuModel>();
            _rows = new List<ChiTieuModel>();
        }

        public IList<ChiTieuModel> Rows { get { return _rows; } }

        // Trả về DataTable đã bind sẵn; số cột động lấy từ phieu.cot.
        public DataTable Build(GridView view, CsPhieuChamSocModel phieu)
        {
            _chiTieuByMaso.Clear();
            _rows = _ctx.GetChiTieuApDung(phieu.Maloai);

            var table = new DataTable("phieu");
            table.Columns.Add(ColMaso, typeof(string));
            table.Columns.Add(ColNhom, typeof(string));
            table.Columns.Add(ColChiTieu, typeof(string));
            table.Columns.Add(ColDonVi, typeof(string));

            for (var i = 0; i < phieu.Cot.Count; i++)
            {
                table.Columns.Add(ColName(i), typeof(string));
            }

            foreach (var ct in _rows)
            {
                _chiTieuByMaso[ct.Maso] = ct;
                var row = table.NewRow();
                row[ColMaso] = ct.Maso;
                row[ColNhom] = _ctx.GetTenNhomDayDu(ct.Manhom);
                row[ColChiTieu] = ct.Diengiai + (string.IsNullOrEmpty(ct.Donvi) ? "" : " (" + ct.Donvi + ")");
                row[ColDonVi] = ct.Donvi;
                for (var i = 0; i < phieu.Cot.Count; i++)
                {
                    row[ColName(i)] = CellDisplay(ct, phieu.Cot[i]);
                }
                table.Rows.Add(row);
            }

            BindColumns(view, phieu);
            return table;
        }

        public static string ColName(int index)
        {
            return "C" + (index + 1);
        }

        // Header cột động: "C1 - 07:00 (31/03)"
        public static string ColCaption(int index, CsCotThoiDiemModel cot)
        {
            var gio = string.IsNullOrEmpty(cot.Gio) ? "" : cot.Gio;
            var ngay = "";
            try { ngay = cot.NgayDate().ToString("dd/MM"); }
            catch { ngay = cot.Ngay; }
            return string.Format("C{0} - {1} ({2})", index + 1, gio, ngay);
        }

        private void BindColumns(GridView view, CsPhieuChamSocModel phieu)
        {
            view.Columns.Clear();
            AddFixed(view, ColNhom, "Nhóm", 150);
            AddFixed(view, ColChiTieu, "Chỉ tiêu", 200);

            for (var i = 0; i < phieu.Cot.Count; i++)
            {
                var col = view.Columns.AddVisible(ColName(i));
                col.Caption = ColCaption(i, phieu.Cot[i]);
                col.OptionsColumn.AllowSort = DevExpress.Utils.DefaultBoolean.False;
                col.Width = 110;
            }

            // Cột maso ẩn để tra cứu chỉ tiêu theo dòng.
            var hidden = view.Columns.Add();
            hidden.FieldName = ColMaso;
            hidden.Visible = false;

            view.OptionsView.ShowGroupPanel = false;
            view.OptionsBehavior.Editable = true;
        }

        private void AddFixed(GridView view, string field, string caption, int width)
        {
            var col = view.Columns.AddVisible(field);
            col.Caption = caption;
            col.OptionsColumn.AllowEdit = false;
            col.OptionsColumn.ReadOnly = true;
            col.Width = width;
        }

        // Gán editor theo dòng (dùng trong sự kiện CustomRowCellEdit của form).
        public DevExpress.XtraEditors.Repository.RepositoryItem ResolveEditor(GridView view, int rowHandle, GridColumn column)
        {
            if (column == null || IsFixed(column.FieldName))
            {
                return null;
            }
            var maso = Convert.ToString(view.GetRowCellValue(rowHandle, ColMaso));
            ChiTieuModel ct;
            if (string.IsNullOrEmpty(maso) || !_chiTieuByMaso.TryGetValue(maso, out ct))
            {
                return null;
            }
            var giaTri = ct.Kieunhap == "DM" ? _ctx.GetGiaTriTheoType(ct.TypeDm) : new List<GiaTriModel>();
            return _editors.GetEditor(ct, giaTri);
        }

        public static bool IsFixed(string field)
        {
            return field == ColMaso || field == ColNhom || field == ColChiTieu || field == ColDonVi;
        }

        // Hiển thị 1 ô: mã danh mục -> diễn giải; MULTILIST -> nối diễn giải bằng ", "
        private string CellDisplay(ChiTieuModel ct, CsCotThoiDiemModel cot)
        {
            JToken tok = cot.Giatri != null ? cot.Giatri[ct.Maso] : null;
            if (tok == null || tok.Type == JTokenType.Null)
            {
                return string.Empty;
            }

            if (ct.Kieunhap == "DM")
            {
                if (ct.ChonNhieu && tok.Type == JTokenType.Array)
                {
                    var arr = (JArray)tok;
                    return string.Join(", ", arr.Select(x => _ctx.RenderGiaTri(ct.TypeDm, (string)x)));
                }
                return _ctx.RenderGiaTri(ct.TypeDm, (string)tok);
            }
            return tok.ToString();
        }
    }
}
