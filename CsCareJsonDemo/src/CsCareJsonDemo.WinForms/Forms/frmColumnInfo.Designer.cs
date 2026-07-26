namespace CsCareJsonDemo.WinForms.Forms
{
    partial class frmColumnInfo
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
            this.dateNgay = new DevExpress.XtraEditors.DateEdit();
            this.txtGio = new DevExpress.XtraEditors.TextEdit();
            this.txtPhancap = new DevExpress.XtraEditors.TextEdit();
            this.lookNhanVien = new DevExpress.XtraEditors.LookUpEdit();
            this.lblNgay = new DevExpress.XtraEditors.LabelControl();
            this.lblGio = new DevExpress.XtraEditors.LabelControl();
            this.lblPhancap = new DevExpress.XtraEditors.LabelControl();
            this.lblNhanVien = new DevExpress.XtraEditors.LabelControl();
            this.btnOK = new DevExpress.XtraEditors.SimpleButton();
            this.btnCancel = new DevExpress.XtraEditors.SimpleButton();
            ((System.ComponentModel.ISupportInitialize)(this.dateNgay.Properties.CalendarTimeProperties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.dateNgay.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.txtGio.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.txtPhancap.Properties)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.lookNhanVien.Properties)).BeginInit();
            this.SuspendLayout();
            // lblNgay
            this.lblNgay.Location = new System.Drawing.Point(16, 20);
            this.lblNgay.Text = "Ngày:";
            // dateNgay
            this.dateNgay.Location = new System.Drawing.Point(120, 17);
            this.dateNgay.Size = new System.Drawing.Size(180, 20);
            this.dateNgay.Properties.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
                new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            this.dateNgay.Properties.Mask.EditMask = "dd/MM/yyyy";
            // lblGio
            this.lblGio.Location = new System.Drawing.Point(16, 54);
            this.lblGio.Text = "Giờ (HH:mm):";
            // txtGio
            this.txtGio.Location = new System.Drawing.Point(120, 51);
            this.txtGio.Size = new System.Drawing.Size(180, 20);
            // lblPhancap
            this.lblPhancap.Location = new System.Drawing.Point(16, 88);
            this.lblPhancap.Text = "Phân cấp CS:";
            // txtPhancap
            this.txtPhancap.Location = new System.Drawing.Point(120, 85);
            this.txtPhancap.Size = new System.Drawing.Size(180, 20);
            // lblNhanVien
            this.lblNhanVien.Location = new System.Drawing.Point(16, 122);
            this.lblNhanVien.Text = "Điều dưỡng ký:";
            // lookNhanVien
            this.lookNhanVien.Location = new System.Drawing.Point(120, 119);
            this.lookNhanVien.Size = new System.Drawing.Size(180, 20);
            this.lookNhanVien.Properties.Buttons.AddRange(new DevExpress.XtraEditors.Controls.EditorButton[] {
                new DevExpress.XtraEditors.Controls.EditorButton(DevExpress.XtraEditors.Controls.ButtonPredefines.Combo)});
            // btnOK
            this.btnOK.Location = new System.Drawing.Point(120, 160);
            this.btnOK.Size = new System.Drawing.Size(85, 28);
            this.btnOK.Text = "Đồng ý";
            this.btnOK.Click += new System.EventHandler(this.btnOK_Click);
            // btnCancel
            this.btnCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.btnCancel.Location = new System.Drawing.Point(215, 160);
            this.btnCancel.Size = new System.Drawing.Size(85, 28);
            this.btnCancel.Text = "Hủy";
            // frmColumnInfo
            this.AcceptButton = this.btnOK;
            this.CancelButton = this.btnCancel;
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 14F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(320, 205);
            this.Controls.Add(this.btnCancel);
            this.Controls.Add(this.btnOK);
            this.Controls.Add(this.lookNhanVien);
            this.Controls.Add(this.txtPhancap);
            this.Controls.Add(this.txtGio);
            this.Controls.Add(this.dateNgay);
            this.Controls.Add(this.lblNhanVien);
            this.Controls.Add(this.lblPhancap);
            this.Controls.Add(this.lblGio);
            this.Controls.Add(this.lblNgay);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Thông tin cột thời điểm";
            ((System.ComponentModel.ISupportInitialize)(this.dateNgay.Properties.CalendarTimeProperties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.dateNgay.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.txtGio.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.txtPhancap.Properties)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.lookNhanVien.Properties)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private DevExpress.XtraEditors.DateEdit dateNgay;
        private DevExpress.XtraEditors.TextEdit txtGio;
        private DevExpress.XtraEditors.TextEdit txtPhancap;
        private DevExpress.XtraEditors.LookUpEdit lookNhanVien;
        private DevExpress.XtraEditors.LabelControl lblNgay;
        private DevExpress.XtraEditors.LabelControl lblGio;
        private DevExpress.XtraEditors.LabelControl lblPhancap;
        private DevExpress.XtraEditors.LabelControl lblNhanVien;
        private DevExpress.XtraEditors.SimpleButton btnOK;
        private DevExpress.XtraEditors.SimpleButton btnCancel;
    }
}
