using Pacioli.Language.Resources;
using Pacioli.WindowsApp.Util;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Pacioli.WindowsApp.Controls.Rating
{
    public partial class HinweisFeld : UserControl
    {
        public HinweisFeld()
        {
            InitializeComponent();
            flowLayoutPanel1.BackColor = Theme.Colors.FeedbackBar;
            AddDisclaimer();
        }

        /*
         * The disclaimer sits in the right corner of the bar. The label docks to the right
         * side, the panel with the rating button fills the rest. The label comes after the
         * panel in the control collection, thus the layout docks it first.
         */
        private void AddDisclaimer()
        {
            var disclaimer = new Label
            {
                Name = "disclaimerLabel",
                Text = Resources.disclaimer,
                AutoSize = true,
                Dock = DockStyle.Right,
                TextAlign = ContentAlignment.TopRight,
                Padding = new Padding(0, label1.Margin.Top, 10, 0),
                ForeColor = Theme.Colors.FeedbackText
            };

            /* The label is not as high as the bar, thus the bar itself gets the color of the panel. */
            BackColor = flowLayoutPanel1.BackColor;
            Controls.Add(disclaimer);
        }

        private void button1_Click(object sender, EventArgs e)
        {
            var ratingForm = new RatingForm();
            ratingForm.ShowDialog();
        }
    }
}
