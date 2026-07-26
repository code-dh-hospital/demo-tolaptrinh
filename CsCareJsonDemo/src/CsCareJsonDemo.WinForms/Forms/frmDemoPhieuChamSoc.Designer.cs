namespace CsCareJsonDemo.WinForms.Forms
{
    partial class frmDemoPhieuChamSoc
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.tpTop = new DevExpress.XtraEditors.PanelControl();
            this.btnMoDanhMuc = new DevExpress.XtraEditors.SimpleButton();
            this.btnMoPhieu = new DevExpress.XtraEditors.SimpleButton();
            this.btnPhieuMoiC1 = new DevExpress.XtraEditors.SimpleButton();
            this.btnPhieuMoiC23 = new DevExpress.XtraEditors.SimpleButton();
            this.btnThemCot = new DevExpress.XtraEditors.SimpleButton();
            this.btnCopyCot = new DevExpress.XtraEditors.SimpleButton();
            this.btnSuaCot = new DevExpress.XtraEditors.SimpleButton();
            this.btnXoaCot = new DevExpress.XtraEditors.SimpleButton();
            this.btnLuu = new DevExpress.XtraEditors.SimpleButton();
            this.btnLoadLai = new DevExpress.XtraEditors.SimpleButton();
            this.btnInReport = new DevExpress.XtraEditors.SimpleButton();
            this.lblHeader = new DevExpress.XtraEditors.LabelControl();
            this.gridPhieu = new DevExpress.XtraGrid.GridControl();
            this.gridView = new DevExpress.XtraGrid.Views.Grid.GridView();
            this.statusBar = new DevExpress.XtraEditors.LabelControl();
            ((System.ComponentModel.ISupportInitialize)(this.tpTop)).BeginInit();
            this.tpTop.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.gridPhieu)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.gridView)).BeginInit();
            this.SuspendLayout();
            // tpTop
            this.tpTop.Controls.Add(this.btnMoDanhMuc);
            this.tpTop.Controls.Add(this.btnMoPhieu);
            this.tpTop.Controls.Add(this.btnPhieuMoiC1);
            this.tpTop.Controls.Add(this.btnPhieuMoiC23);
            this.tpTop.Controls.Add(this.btnThemCot);
            this.tpTop.Controls.Add(this.btnCopyCot);
            this.tpTop.Controls.Add(this.btnSuaCot);
            this.tpTop.Controls.Add(this.btnXoaCot);
            this.tpTop.Controls.Add(this.btnLuu);
            this.tpTop.Controls.Add(this.btnLoadLai);
            this.tpTop.Controls.Add(this.btnInReport);
            this.tpTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.tpTop.Location = new System.Drawing.Point(0, 0);
            this.tpTop.Size = new System.Drawing.Size(1100, 76);
            // Row 1 buttons
            this.btnMoDanhMuc.Location = new System.Drawing.Point(8, 8);
            this.btnMoDanhMuc.Size = new System.Drawing.Size(110, 28);
            this.btnMoDanhMuc.Text = "Mở danh mục";
            this.btnMoDanhMuc.Click += new System.EventHandler(this.btnMoDanhMuc_Click);
            this.btnMoPhieu.Location = new System.Drawing.Point(122, 8);
            this.btnMoPhieu.Size = new System.Drawing.Size(110, 28);
            this.btnMoPhieu.Text = "Mở phiếu JSON";
            this.btnMoPhieu.Click += new System.EventHandler(this.btnMoPhieu_Click);
            this.btnPhieuMoiC1.Location = new System.Drawing.Point(236, 8);
            this.btnPhieuMoiC1.Size = new System.Drawing.Size(110, 28);
            this.btnPhieuMoiC1.Text = "Phiếu mới Cấp 1";
            this.btnPhieuMoiC1.Click += new System.EventHandler(this.btnPhieuMoiC1_Click);
            this.btnPhieuMoiC23.Location = new System.Drawing.Point(350, 8);
            this.btnPhieuMoiC23.Size = new System.Drawing.Size(120, 28);
            this.btnPhieuMoiC23.Text = "Phiếu mới Cấp 2-3";
            this.btnPhieuMoiC23.Click += new System.EventHandler(this.btnPhieuMoiC23_Click);
            this.btnLuu.Location = new System.Drawing.Point(880, 8);
            this.btnLuu.Size = new System.Drawing.Size(100, 28);
            this.btnLuu.Text = "Lưu thành file";
            this.btnLuu.Click += new System.EventHandler(this.btnLuu_Click);
            this.btnLoadLai.Location = new System.Drawing.Point(984, 8);
            this.btnLoadLai.Size = new System.Drawing.Size(100, 28);
            this.btnLoadLai.Text = "Load lại";
            this.btnLoadLai.Click += new System.EventHandler(this.btnLoadLai_Click);
            // Row 2 buttons (column ops + print)
            this.btnThemCot.Location = new System.Drawing.Point(8, 42);
            this.btnThemCot.Size = new System.Drawing.Size(90, 28);
            this.btnThemCot.Text = "+ Thêm cột";
            this.btnThemCot.Click += new System.EventHandler(this.btnThemCot_Click);
            this.btnCopyCot.Location = new System.Drawing.Point(102, 42);
            this.btnCopyCot.Size = new System.Drawing.Size(110, 28);
            this.btnCopyCot.Text = "Copy cột trước";
            this.btnCopyCot.Click += new System.EventHandler(this.btnCopyCot_Click);
            this.btnSuaCot.Location = new System.Drawing.Point(216, 42);
            this.btnSuaCot.Size = new System.Drawing.Size(90, 28);
            this.btnSuaCot.Text = "Sửa cột";
            this.btnSuaCot.Click += new System.EventHandler(this.btnSuaCot_Click);
            this.btnXoaCot.Location = new System.Drawing.Point(310, 42);
            this.btnXoaCot.Size = new System.Drawing.Size(90, 28);
            this.btnXoaCot.Text = "Xóa cột";
            this.btnXoaCot.Click += new System.EventHandler(this.btnXoaCot_Click);
            this.btnInReport.Location = new System.Drawing.Point(984, 42);
            this.btnInReport.Size = new System.Drawing.Size(100, 28);
            this.btnInReport.Text = "In report động";
            this.btnInReport.Click += new System.EventHandler(this.btnInReport_Click);
            // lblHeader
            this.lblHeader.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblHeader.Location = new System.Drawing.Point(0, 76);
            this.lblHeader.Size = new System.Drawing.Size(1100, 32);
            this.lblHeader.Padding = new System.Windows.Forms.Padding(8, 8, 8, 8);
            this.lblHeader.Text = "Chưa nạp danh mục / phiếu.";
            this.lblHeader.Appearance.Font = new System.Drawing.Font("Tahoma", 9F, System.Drawing.FontStyle.Bold);
            // gridPhieu
            this.gridPhieu.Dock = System.Windows.Forms.DockStyle.Fill;
            this.gridPhieu.Location = new System.Drawing.Point(0, 108);
            this.gridPhieu.MainView = this.gridView;
            this.gridPhieu.Size = new System.Drawing.Size(1100, 534);
            this.gridPhieu.ViewCollection.AddRange(new DevExpress.XtraGrid.Views.Base.BaseView[] {
                this.gridView});
            // gridView
            this.gridView.GridControl = this.gridPhieu;
            this.gridView.OptionsView.ShowGroupPanel = false;
            this.gridView.OptionsView.RowAutoHeight = true;
            this.gridView.OptionsBehavior.Editable = true;
            // statusBar
            this.statusBar.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.statusBar.Location = new System.Drawing.Point(0, 642);
            this.statusBar.Size = new System.Drawing.Size(1100, 22);
            this.statusBar.Padding = new System.Windows.Forms.Padding(8, 4, 8, 4);
            this.statusBar.Text = "Sẵn sàng.";
            // frmDemoPhieuChamSoc
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 14F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1100, 664);
            this.Controls.Add(this.gridPhieu);
            this.Controls.Add(this.statusBar);
            this.Controls.Add(this.lblHeader);
            this.Controls.Add(this.tpTop);
            this.Text = "Demo Phiếu chăm sóc (JSONC) - CsCareJsonDemo";
            this.WindowState = System.Windows.Forms.FormWindowState.Maximized;
            ((System.ComponentModel.ISupportInitialize)(this.tpTop)).EndInit();
            this.tpTop.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.gridPhieu)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.gridView)).EndInit();
            this.ResumeLayout(false);
        }

        private DevExpress.XtraEditors.PanelControl tpTop;
        private DevExpress.XtraEditors.SimpleButton btnMoDanhMuc;
        private DevExpress.XtraEditors.SimpleButton btnMoPhieu;
        private DevExpress.XtraEditors.SimpleButton btnPhieuMoiC1;
        private DevExpress.XtraEditors.SimpleButton btnPhieuMoiC23;
        private DevExpress.XtraEditors.SimpleButton btnThemCot;
        private DevExpress.XtraEditors.SimpleButton btnCopyCot;
        private DevExpress.XtraEditors.SimpleButton btnSuaCot;
        private DevExpress.XtraEditors.SimpleButton btnXoaCot;
        private DevExpress.XtraEditors.SimpleButton btnLuu;
        private DevExpress.XtraEditors.SimpleButton btnLoadLai;
        private DevExpress.XtraEditors.SimpleButton btnInReport;
        private DevExpress.XtraEditors.LabelControl lblHeader;
        private DevExpress.XtraGrid.GridControl gridPhieu;
        private DevExpress.XtraGrid.Views.Grid.GridView gridView;
        private DevExpress.XtraEditors.LabelControl statusBar;
    }
}
