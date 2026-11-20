namespace Pacioli.WindowsApp.Controls
{
    partial class RecordPanel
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

        #region Component Designer generated code

        /// <summary> 
        /// Required method for Designer support - do not modify 
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            F_TablePanel = new TableLayoutPanel();
            F_FileNameTb = new TextBox();
            F_AttachmentsPanel = new FlowLayoutPanel();
            attachmentInfoLbl = new Label();
            F_DragDropPanel = new Panel();
            F_DragDropLabel = new Label();
            FF_ButtonPanel = new FlowLayoutPanel();
            FF_ShowXmlButton = new Button();
            FF_ShowValidationButton = new Button();
            FF_ValidationStatusLabel = new Label();
            FF_CloseButton = new Button();
            F_ButtonRow = new TableLayoutPanel();
            FF_UsageLabel = new Label();
            F_TablePanel.SuspendLayout();
            F_AttachmentsPanel.SuspendLayout();
            F_DragDropPanel.SuspendLayout();
            FF_ButtonPanel.SuspendLayout();
            F_ButtonRow.SuspendLayout();
            SuspendLayout();
            // 
            // F_TablePanel
            // 
            F_TablePanel.AllowDrop = true;
            F_TablePanel.AutoSize = true;
            F_TablePanel.ColumnCount = 5;
            F_TablePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44F));
            F_TablePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
            F_TablePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
            F_TablePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
            F_TablePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 10F));
            F_TablePanel.Controls.Add(F_FileNameTb, 1, 3);
            F_TablePanel.Controls.Add(F_AttachmentsPanel, 4, 1);
            F_TablePanel.Controls.Add(F_DragDropPanel, 4, 2);
            F_TablePanel.Controls.Add(F_ButtonRow, 1, 0);
            F_TablePanel.Dock = DockStyle.Fill;
            F_TablePanel.Location = new Point(0, 0);
            F_TablePanel.Margin = new Padding(3, 4, 3, 4);
            F_TablePanel.Name = "F_TablePanel";
            F_TablePanel.RowCount = 4;
            F_TablePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 55F));
            F_TablePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            F_TablePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            F_TablePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            F_TablePanel.Size = new Size(1661, 1162);
            F_TablePanel.TabIndex = 2;
            // 
            // F_FileNameTb
            // 
            F_TablePanel.SetColumnSpan(F_FileNameTb, 4);
            F_FileNameTb.Dock = DockStyle.Fill;
            F_FileNameTb.Location = new Point(47, 1125);
            F_FileNameTb.Margin = new Padding(3, 4, 3, 4);
            F_FileNameTb.Multiline = true;
            F_FileNameTb.Name = "F_FileNameTb";
            F_FileNameTb.ReadOnly = true;
            F_FileNameTb.Size = new Size(1611, 33);
            F_FileNameTb.TabIndex = 5;
            // 
            // F_AttachmentsPanel
            // 
            F_AttachmentsPanel.BorderStyle = BorderStyle.FixedSingle;
            F_AttachmentsPanel.Controls.Add(attachmentInfoLbl);
            F_AttachmentsPanel.Dock = DockStyle.Fill;
            F_AttachmentsPanel.FlowDirection = FlowDirection.TopDown;
            F_AttachmentsPanel.Font = new Font("Segoe UI", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
            F_AttachmentsPanel.Location = new Point(1502, 58);
            F_AttachmentsPanel.Name = "F_AttachmentsPanel";
            F_AttachmentsPanel.Size = new Size(156, 527);
            F_AttachmentsPanel.TabIndex = 8;
            // 
            // attachmentInfoLbl
            // 
            attachmentInfoLbl.AutoSize = true;
            attachmentInfoLbl.Font = new Font("Segoe UI", 11F, FontStyle.Regular, GraphicsUnit.Point, 0);
            attachmentInfoLbl.Location = new Point(3, 0);
            attachmentInfoLbl.Name = "attachmentInfoLbl";
            attachmentInfoLbl.Size = new Size(99, 60);
            attachmentInfoLbl.TabIndex = 0;
            attachmentInfoLbl.Text = "Keine Anhänge";
            // 
            // F_DragDropPanel
            // 
            F_DragDropPanel.BackColor = SystemColors.ScrollBar;
            F_DragDropPanel.BorderStyle = BorderStyle.FixedSingle;
            F_DragDropPanel.Controls.Add(F_DragDropLabel);
            F_DragDropPanel.Dock = DockStyle.Fill;
            F_DragDropPanel.Font = new Font("Segoe UI", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
            F_DragDropPanel.Location = new Point(1502, 591);
            F_DragDropPanel.Name = "F_DragDropPanel";
            F_DragDropPanel.Size = new Size(156, 527);
            F_DragDropPanel.TabIndex = 9;
            // 
            // F_DragDropLabel
            // 
            F_DragDropLabel.AutoSize = true;
            F_DragDropLabel.Dock = DockStyle.Fill;
            F_DragDropLabel.Location = new Point(0, 0);
            F_DragDropLabel.Name = "F_DragDropLabel";
            F_DragDropLabel.Size = new Size(209, 32);
            F_DragDropLabel.TabIndex = 0;
            F_DragDropLabel.Text = "Drag && Drop Here";
            // 
            // F_ButtonRow
            // 
            F_ButtonRow.ColumnCount = 2;
            F_ButtonRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            F_ButtonRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            F_ButtonRow.Controls.Add(FF_ButtonPanel, 0, 0);
            F_ButtonRow.Controls.Add(FF_UsageLabel, 1, 0);
            F_TablePanel.SetColumnSpan(F_ButtonRow, 4);
            F_ButtonRow.Dock = DockStyle.Fill;
            F_ButtonRow.Location = new Point(47, 3);
            F_ButtonRow.Margin = new Padding(0);
            F_ButtonRow.Name = "F_ButtonRow";
            F_ButtonRow.RowCount = 1;
            F_ButtonRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            F_ButtonRow.Size = new Size(1611, 55);
            F_ButtonRow.TabIndex = 10;
            // 
            // FF_UsageLabel
            // 
            FF_UsageLabel.Anchor = AnchorStyles.Right;
            FF_UsageLabel.AutoSize = true;
            FF_UsageLabel.Font = new Font("Segoe UI", 11F, FontStyle.Regular, GraphicsUnit.Point, 0);
            FF_UsageLabel.ForeColor = SystemColors.GrayText;
            FF_UsageLabel.Location = new Point(1608, 15);
            FF_UsageLabel.Name = "FF_UsageLabel";
            FF_UsageLabel.Size = new Size(0, 25);
            FF_UsageLabel.TabIndex = 1;
            // 
            // FF_ButtonPanel
            // 
            FF_ButtonPanel.Controls.Add(FF_ShowXmlButton);
            FF_ButtonPanel.Controls.Add(FF_ShowValidationButton);
            FF_ButtonPanel.Controls.Add(FF_ValidationStatusLabel);
            FF_ButtonPanel.Controls.Add(FF_CloseButton);
            FF_ButtonPanel.Dock = DockStyle.Fill;
            FF_ButtonPanel.Location = new Point(3, 3);
            FF_ButtonPanel.Name = "FF_ButtonPanel";
            FF_ButtonPanel.Size = new Size(1600, 49);
            FF_ButtonPanel.TabIndex = 10;
            // 
            // FF_ShowXmlButton
            // 
            FF_ShowXmlButton.BackColor = Color.MediumSlateBlue;
            FF_ShowXmlButton.ForeColor = Color.White;
            FF_ShowXmlButton.Location = new Point(3, 3);
            FF_ShowXmlButton.Name = "FF_ShowXmlButton";
            FF_ShowXmlButton.Size = new Size(112, 46);
            FF_ShowXmlButton.TabIndex = 0;
            FF_ShowXmlButton.Text = "XML";
            FF_ShowXmlButton.UseVisualStyleBackColor = false;
            FF_ShowXmlButton.Click += FF_ShowXmlButton_Click;
            // 
            // FF_ShowValidationButton
            // 
            FF_ShowValidationButton.AutoSize = true;
            FF_ShowValidationButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FF_ShowValidationButton.BackColor = Color.SlateGray;
            FF_ShowValidationButton.ForeColor = Color.White;
            FF_ShowValidationButton.Location = new Point(121, 3);
            FF_ShowValidationButton.MinimumSize = new Size(112, 46);
            FF_ShowValidationButton.Name = "FF_ShowValidationButton";
            FF_ShowValidationButton.Size = new Size(112, 46);
            FF_ShowValidationButton.TabIndex = 1;
            FF_ShowValidationButton.UseVisualStyleBackColor = false;
            FF_ShowValidationButton.Click += FF_ShowValidationButton_Click;
            // 
            // FF_ValidationStatusLabel
            // 
            FF_ValidationStatusLabel.AutoSize = true;
            FF_ValidationStatusLabel.Cursor = Cursors.Hand;
            FF_ValidationStatusLabel.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            FF_ValidationStatusLabel.Location = new Point(239, 3);
            FF_ValidationStatusLabel.Margin = new Padding(3);
            FF_ValidationStatusLabel.MinimumSize = new Size(112, 46);
            FF_ValidationStatusLabel.Name = "FF_ValidationStatusLabel";
            FF_ValidationStatusLabel.Padding = new Padding(12, 0, 12, 0);
            FF_ValidationStatusLabel.Size = new Size(112, 46);
            FF_ValidationStatusLabel.TabIndex = 2;
            FF_ValidationStatusLabel.TextAlign = ContentAlignment.MiddleCenter;
            FF_ValidationStatusLabel.Visible = false;
            FF_ValidationStatusLabel.Click += FF_ValidationStatusLabel_Click;
            // 
            // FF_CloseButton
            // 
            FF_CloseButton.AutoSize = true;
            FF_CloseButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FF_CloseButton.BackColor = Color.SlateGray;
            FF_CloseButton.ForeColor = Color.White;
            FF_CloseButton.Location = new Point(357, 3);
            FF_CloseButton.MinimumSize = new Size(112, 46);
            FF_CloseButton.Name = "FF_CloseButton";
            FF_CloseButton.Size = new Size(112, 46);
            FF_CloseButton.TabIndex = 3;
            FF_CloseButton.UseVisualStyleBackColor = false;
            FF_CloseButton.Click += FF_CloseButton_Click;
            // 
            // RecordPanel
            // 
            AutoScaleDimensions = new SizeF(10F, 25F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(F_TablePanel);
            Name = "RecordPanel";
            Size = new Size(1661, 1162);
            F_TablePanel.ResumeLayout(false);
            F_TablePanel.PerformLayout();
            F_AttachmentsPanel.ResumeLayout(false);
            F_AttachmentsPanel.PerformLayout();
            F_DragDropPanel.ResumeLayout(false);
            F_DragDropPanel.PerformLayout();
            FF_ButtonPanel.ResumeLayout(false);
            FF_ButtonPanel.PerformLayout();
            F_ButtonRow.ResumeLayout(false);
            F_ButtonRow.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private TableLayoutPanel F_TablePanel;
        private TextBox F_FileNameTb;
        private FlowLayoutPanel F_AttachmentsPanel;
        private Label attachmentInfoLbl;
        private Panel F_DragDropPanel;
        private Label F_DragDropLabel;
        private FlowLayoutPanel FF_ButtonPanel;
        private Button FF_ShowXmlButton;
        private Button FF_CloseButton;
        private Button FF_ShowValidationButton;
        private Label FF_ValidationStatusLabel;
        private TableLayoutPanel F_ButtonRow;
        private Label FF_UsageLabel;
    }
}
