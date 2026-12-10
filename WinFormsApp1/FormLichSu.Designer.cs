namespace QuanLyChamCong
{
    partial class FormLichSu
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            dgvLichSu = new DataGridView();
            btnDong = new Button();
            btnTaiLichSu = new Button();
            btnXuatExcel = new Button();
            ((System.ComponentModel.ISupportInitialize)dgvLichSu).BeginInit();
            SuspendLayout();
            // 
            // dgvLichSu
            // 
            dgvLichSu.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvLichSu.Location = new Point(34, 74);
            dgvLichSu.Margin = new Padding(4);
            dgvLichSu.Name = "dgvLichSu";
            dgvLichSu.RowHeadersWidth = 51;
            dgvLichSu.Size = new Size(782, 286);
            dgvLichSu.TabIndex = 0;
            // 
            // btnDong
            // 
            btnDong.Location = new Point(599, 386);
            btnDong.Margin = new Padding(4);
            btnDong.Name = "btnDong";
            btnDong.Size = new Size(218, 64);
            btnDong.TabIndex = 1;
            btnDong.Text = "Đóng";
            btnDong.UseVisualStyleBackColor = true;
            btnDong.Click += btnDong_Click_1;
            // 
            // btnTaiLichSu
            // 
            btnTaiLichSu.Location = new Point(324, 386);
            btnTaiLichSu.Margin = new Padding(4);
            btnTaiLichSu.Name = "btnTaiLichSu";
            btnTaiLichSu.Size = new Size(218, 64);
            btnTaiLichSu.TabIndex = 2;
            btnTaiLichSu.Text = "Tải Lịch Sử";
            btnTaiLichSu.UseVisualStyleBackColor = true;
            btnTaiLichSu.Click += btnTaiLichSu_Click_1;
            // 
            // btnXuatExcel
            // 
            btnXuatExcel.Location = new Point(34, 386);
            btnXuatExcel.Name = "btnXuatExcel";
            btnXuatExcel.Size = new Size(218, 64);
            btnXuatExcel.TabIndex = 3;
            btnXuatExcel.Text = "Xuất Excel";
            btnXuatExcel.UseVisualStyleBackColor = true;
            btnXuatExcel.Click += btnXuatExcel_Click;
            // 
            // FormLichSu
            // 
            AutoScaleDimensions = new SizeF(10F, 25F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1142, 611);
            Controls.Add(btnXuatExcel);
            Controls.Add(btnTaiLichSu);
            Controls.Add(btnDong);
            Controls.Add(dgvLichSu);
            Margin = new Padding(4);
            Name = "FormLichSu";
            Text = "FormLichSu";
            Load += FormLichSu_Load;
            ((System.ComponentModel.ISupportInitialize)dgvLichSu).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private DataGridView dgvLichSu;
        private Button btnDong;
        private Button btnTaiLichSu;
        private Button btnXuatExcel;
    }
}