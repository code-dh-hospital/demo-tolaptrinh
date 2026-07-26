using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CsCareJsonDemo.Domain.Models;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.Domain.Services
{
    // 1 lỗi validate (để hiển thị cho người dùng / test kiểm chứng).
    public sealed class ValidationError
    {
        public string Code { get; set; }     // REQUIRED | MIN | MAX | DUP_TIME | BAD_NUMBER | NO_COLUMN
        public int ColumnIndex { get; set; }  // -1 nếu lỗi cấp phiếu
        public string ChiTieu { get; set; }   // maso chỉ tiêu (nếu có)
        public string Message { get; set; }

        public override string ToString()
        {
            return string.Format("[{0}] {1}", Code, Message);
        }
    }

    // P3 - Validate phiếu THUẦN trước khi lưu. Không phụ thuộc DevExpress.
    // Quy tắc:
    //   1. Phiếu phải có ít nhất 1 cột thời điểm.
    //   2. Không được trùng (ngay + gio) giữa các cột.
    //   3. Chỉ tiêu SO: giá trị phải là số; nếu có gt_min/gt_max thì phải nằm trong khoảng.
    //   4. (Tùy chọn) Chỉ tiêu bắt buộc: hiện danh mục chưa có cờ "bắt buộc" riêng,
    //      nên validate bắt buộc dựa trên danh sách requiredMaso truyền vào (mặc định rỗng).
    public sealed class PhieuValidator
    {
        // chiTieuApDung: danh sách chỉ tiêu áp dụng cho maloai của phiếu (để tra gt_min/gt_max/kieunhap).
        // requiredMaso: (tùy chọn) mã chỉ tiêu bắt buộc phải có giá trị ở MỌI cột.
        public IList<ValidationError> Validate(
            CsPhieuChamSocModel phieu,
            IEnumerable<ChiTieuModel> chiTieuApDung,
            IEnumerable<string> requiredMaso = null)
        {
            var errors = new List<ValidationError>();
            if (phieu == null)
            {
                errors.Add(new ValidationError { Code = "NO_COLUMN", ColumnIndex = -1, Message = "Phiếu rỗng." });
                return errors;
            }

            if (phieu.Cot == null || phieu.Cot.Count == 0)
            {
                errors.Add(new ValidationError
                {
                    Code = "NO_COLUMN",
                    ColumnIndex = -1,
                    Message = "Phiếu chưa có cột thời điểm nào."
                });
                return errors;
            }

            var ctByMaso = (chiTieuApDung ?? Enumerable.Empty<ChiTieuModel>())
                .Where(c => c != null && c.Maso != null)
                .GroupBy(c => c.Maso)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

            var required = new HashSet<string>(
                requiredMaso ?? Enumerable.Empty<string>(), StringComparer.Ordinal);

            // 2. Trùng ngày + giờ.
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < phieu.Cot.Count; i++)
            {
                var cot = phieu.Cot[i];
                var key = (cot.Ngay ?? "") + " " + (cot.Gio ?? "");
                int prev;
                if (seen.TryGetValue(key, out prev))
                {
                    errors.Add(new ValidationError
                    {
                        Code = "DUP_TIME",
                        ColumnIndex = i,
                        Message = string.Format("Cột {0} trùng thời điểm với cột {1} ({2}).", i + 1, prev + 1, key.Trim())
                    });
                }
                else
                {
                    seen[key] = i;
                }
            }

            // 3 + 4. Validate giá trị từng cột.
            for (var i = 0; i < phieu.Cot.Count; i++)
            {
                var cot = phieu.Cot[i];
                var giatri = cot.Giatri ?? new JObject();

                // 4. Bắt buộc.
                foreach (var req in required)
                {
                    var tok = giatri[req];
                    if (tok == null || tok.Type == JTokenType.Null ||
                        (tok.Type == JTokenType.String && string.IsNullOrWhiteSpace((string)tok)))
                    {
                        var ten = ctByMaso.ContainsKey(req) ? ctByMaso[req].Diengiai : req;
                        errors.Add(new ValidationError
                        {
                            Code = "REQUIRED",
                            ColumnIndex = i,
                            ChiTieu = req,
                            Message = string.Format("Cột {0}: thiếu chỉ tiêu bắt buộc '{1}'.", i + 1, ten)
                        });
                    }
                }

                // 3. Số + min/max.
                foreach (var prop in giatri.Properties())
                {
                    ChiTieuModel ct;
                    if (!ctByMaso.TryGetValue(prop.Name, out ct))
                    {
                        continue;
                    }
                    if (ct.Kieunhap != "SO")
                    {
                        continue;
                    }
                    var tok = prop.Value;
                    if (tok == null || tok.Type == JTokenType.Null)
                    {
                        continue;
                    }

                    double num;
                    if (!TryGetNumber(tok, out num))
                    {
                        errors.Add(new ValidationError
                        {
                            Code = "BAD_NUMBER",
                            ColumnIndex = i,
                            ChiTieu = ct.Maso,
                            Message = string.Format("Cột {0}: '{1}' không phải số hợp lệ ({2}).", i + 1, ct.Diengiai, tok)
                        });
                        continue;
                    }

                    if (ct.GtMin.HasValue && num < ct.GtMin.Value)
                    {
                        errors.Add(new ValidationError
                        {
                            Code = "MIN",
                            ColumnIndex = i,
                            ChiTieu = ct.Maso,
                            Message = string.Format("Cột {0}: '{1}' = {2} nhỏ hơn min {3}.", i + 1, ct.Diengiai, num, ct.GtMin.Value)
                        });
                    }
                    if (ct.GtMax.HasValue && num > ct.GtMax.Value)
                    {
                        errors.Add(new ValidationError
                        {
                            Code = "MAX",
                            ColumnIndex = i,
                            ChiTieu = ct.Maso,
                            Message = string.Format("Cột {0}: '{1}' = {2} lớn hơn max {3}.", i + 1, ct.Diengiai, num, ct.GtMax.Value)
                        });
                    }
                }
            }

            return errors;
        }

        private static bool TryGetNumber(JToken tok, out double num)
        {
            num = 0;
            if (tok.Type == JTokenType.Integer || tok.Type == JTokenType.Float)
            {
                num = (double)tok;
                return true;
            }
            if (tok.Type == JTokenType.String)
            {
                var s = (string)tok;
                return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out num) ||
                       double.TryParse(s, NumberStyles.Any, CultureInfo.CurrentCulture, out num);
            }
            return false;
        }
    }
}
