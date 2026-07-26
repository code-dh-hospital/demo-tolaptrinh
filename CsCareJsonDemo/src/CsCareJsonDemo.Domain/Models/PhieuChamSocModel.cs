using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.Domain.Models
{
    // Tương đương header cs_phieuchamsoc + cot[] (mô phỏng cs_phieuchamsoc_ct)
    public class CsPhieuChamSocModel
    {
        [JsonProperty("idchamsoc")] public long Idchamsoc { get; set; }
        [JsonProperty("maloai")] public string Maloai { get; set; }
        [JsonProperty("mabn")] public string Mabn { get; set; }
        [JsonProperty("makb")] public string Makb { get; set; }
        [JsonProperty("maba")] public string Maba { get; set; }
        [JsonProperty("iddienbien")] public long Iddienbien { get; set; }
        [JsonProperty("ngaychamsoc")] public string Ngaychamsoc { get; set; }
        [JsonProperty("hanhchinh")] public JObject Hanhchinh { get; set; }
        [JsonProperty("thongtinchung")] public JObject Thongtinchung { get; set; }
        [JsonProperty("chandoandd")] public JArray Chandoandd { get; set; }
        [JsonProperty("xoa")] public int Xoa { get; set; }
        [JsonProperty("trangthai")] public int Trangthai { get; set; }
        [JsonProperty("cot")] public List<CsCotThoiDiemModel> Cot { get; set; }

        public CsPhieuChamSocModel()
        {
            Hanhchinh = new JObject();
            Thongtinchung = new JObject();
            Chandoandd = new JArray();
            Cot = new List<CsCotThoiDiemModel>();
        }

        public DateTime NgayChamSocDate()
        {
            return DateUtil.ParseDate(Ngaychamsoc);
        }
    }

    public class CsCotThoiDiemModel
    {
        [JsonProperty("thutu")] public short Thutu { get; set; }
        [JsonProperty("ngay")] public string Ngay { get; set; }
        [JsonProperty("gio")] public string Gio { get; set; }
        [JsonProperty("manv")] public string Manv { get; set; }
        [JsonProperty("tennv_snapshot")] public string TennvSnapshot { get; set; }
        [JsonProperty("ma_phancap")] public string MaPhancap { get; set; }
        [JsonProperty("giatri")] public JObject Giatri { get; set; }
        [JsonProperty("mahoa")] public JObject Mahoa { get; set; }

        public CsCotThoiDiemModel()
        {
            Giatri = new JObject();
            Mahoa = new JObject();
        }

        public DateTime NgayDate()
        {
            return DateUtil.ParseDate(Ngay);
        }

        public TimeSpan GioTime()
        {
            return DateUtil.ParseTime(Gio);
        }
    }

    // Tách riêng để reuse: parse an toàn ngày (yyyy-MM-dd) và giờ (HH:mm)
    public static class DateUtil
    {
        public static DateTime ParseDate(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return DateTime.MinValue;
            }
            DateTime d;
            if (DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
            {
                return d;
            }
            return DateTime.Parse(s, CultureInfo.InvariantCulture);
        }

        public static TimeSpan ParseTime(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return TimeSpan.Zero;
            }
            TimeSpan t;
            if (TimeSpan.TryParseExact(s, @"hh\:mm", CultureInfo.InvariantCulture, out t))
            {
                return t;
            }
            return TimeSpan.Parse(s, CultureInfo.InvariantCulture);
        }
    }
}
