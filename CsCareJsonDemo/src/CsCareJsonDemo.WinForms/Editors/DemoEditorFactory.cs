using System.Collections.Generic;
using CsCareJsonDemo.Domain.Models;
using DevExpress.XtraEditors.Repository;

namespace CsCareJsonDemo.WinForms.Editors
{
    // Tạo và cache RepositoryItem theo maso chỉ tiêu (spec §6.3 / §7 "Quy tắc grid").
    //  SO   -> RepositoryItemSpinEdit (dùng gt_min/gt_max)
    //  TEXT -> RepositoryItemTextEdit
    //  MEMO -> RepositoryItemMemoExEdit
    //  DM   -> RepositoryItemLookUpEdit (hoặc CheckedComboBoxEdit nếu chon_nhieu)
    //  TINH -> readonly (TextEdit readonly)
    public sealed class DemoEditorFactory
    {
        private readonly Dictionary<string, RepositoryItem> _cache;

        public DemoEditorFactory()
        {
            _cache = new Dictionary<string, RepositoryItem>();
        }

        public RepositoryItem GetEditor(ChiTieuModel ct, IList<GiaTriModel> giaTriTheoType)
        {
            RepositoryItem cached;
            if (_cache.TryGetValue(ct.Maso, out cached))
            {
                return cached;
            }

            RepositoryItem item;
            switch (ct.Kieunhap)
            {
                case "SO":
                    item = BuildSpin(ct);
                    break;
                case "MEMO":
                    item = BuildMemo();
                    break;
                case "DM":
                    item = ct.ChonNhieu ? BuildCheckedCombo(giaTriTheoType) : BuildLookup(giaTriTheoType);
                    break;
                case "TINH":
                    item = BuildReadonly();
                    break;
                default: // TEXT và fallback
                    item = new RepositoryItemTextEdit();
                    break;
            }

            _cache[ct.Maso] = item;
            return item;
        }

        private RepositoryItem BuildSpin(ChiTieuModel ct)
        {
            var spin = new RepositoryItemSpinEdit();
            spin.IsFloatValue = true;
            if (ct.GtMin.HasValue || ct.GtMax.HasValue)
            {
                spin.MinValue = (decimal)(ct.GtMin ?? 0);
                spin.MaxValue = (decimal)(ct.GtMax ?? 1000000);
                spin.MaxLength = 12;
            }
            return spin;
        }

        private RepositoryItem BuildMemo()
        {
            var memo = new RepositoryItemMemoExEdit();
            return memo;
        }

        private RepositoryItem BuildReadonly()
        {
            var txt = new RepositoryItemTextEdit();
            txt.ReadOnly = true;
            return txt;
        }

        private RepositoryItem BuildLookup(IList<GiaTriModel> giaTri)
        {
            var look = new RepositoryItemLookUpEdit();
            look.DataSource = giaTri;
            look.DisplayMember = "Diengiai";
            look.ValueMember = "Maso";
            look.NullText = string.Empty;
            look.Columns.Add(new DevExpress.XtraEditors.Controls.LookUpColumnInfo("Diengiai", "Diễn giải"));
            look.ForceInitialize();
            return look;
        }

        // chon_nhieu = true: CheckedComboBoxEdit, giá trị lưu dạng "CHAO,SUA".
        private RepositoryItem BuildCheckedCombo(IList<GiaTriModel> giaTri)
        {
            var combo = new RepositoryItemCheckedComboBoxEdit();
            combo.SeparatorChar = ',';
            foreach (var g in giaTri)
            {
                combo.Items.Add(g.Maso, g.Diengiai, System.Windows.Forms.CheckState.Unchecked, true);
            }
            return combo;
        }
    }
}
