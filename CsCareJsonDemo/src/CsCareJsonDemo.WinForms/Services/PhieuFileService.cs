using System;
using System.IO;
using CsCareJsonDemo.Domain.Models;

namespace CsCareJsonDemo.WinForms.Services
{
    // Mở phiếu JSONC và lưu file output JSON (round-trip).
    public sealed class PhieuFileService
    {
        private readonly JsoncFileService _jsonc;
        private readonly string _outputFolder;

        public PhieuFileService(JsoncFileService jsonc, string outputFolder)
        {
            _jsonc = jsonc;
            _outputFolder = outputFolder;
        }

        public CsPhieuChamSocModel Open(string path)
        {
            return _jsonc.Read<CsPhieuChamSocModel>(path);
        }

        // Lưu thành file output mới (KHÔNG ghi đè file trong DemoData/Phieu).
        public string SaveAs(CsPhieuChamSocModel model)
        {
            if (!Directory.Exists(_outputFolder))
            {
                Directory.CreateDirectory(_outputFolder);
            }
            var fileName = string.Format(
                "cs_phieuchamsoc_{0}_{1:yyyyMMdd_HHmmss}.json",
                model.Idchamsoc, DateTime.Now);
            var path = Path.Combine(_outputFolder, fileName);
            _jsonc.WriteJson(path, model);
            return path;
        }
    }
}
