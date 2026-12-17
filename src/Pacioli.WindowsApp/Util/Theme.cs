using System.Runtime.InteropServices;

namespace Pacioli.WindowsApp.Util
{
    /* The appearance that the user selects in the settings. */
    internal enum ThemeChoice
    {
        /* Light or dark, as the setting of Windows. */
        System,
        Light,
        Dark,
        Blue
    }

    /*
     * The colors of one appearance. The code uses these colors in the place of fixed
     * colors, thus each appearance gets its own colors.
     *
     * The light palette holds the colors of before, thus the light appearance does not
     * change. The dark palette uses the system colors where Windows Forms gives them a
     * dark value, and dark tints where the code had a fixed light color.
     */
    internal sealed record ThemePalette
    {
        /* The background of the windows, the menu and the panels. */
        public required Color Surface { get; init; }

        /* The background of the areas with content: lists, trees, the start screen. */
        public required Color Content { get; init; }

        public required Color Text { get; init; }
        public required Color SubtleText { get; init; }
        public required Color Link { get; init; }
        public required Color Border { get; init; }

        /* The background of an entry below the mouse, for example in the list of recent files. */
        public required Color Hover { get; init; }

        /* The background of a tab that is not selected, and of the close icon below the mouse. */
        public required Color Tab { get; init; }
        public required Color TabIconHover { get; init; }

        /* The titles above the two PDF views. */
        public required Color ContentTitle { get; init; }
        public required Color OriginalTitle { get; init; }
        public required Color TitleText { get; init; }

        /* The colored buttons above the views. Their text is white. */
        public required Color XmlButton { get; init; }
        public required Color NeutralButton { get; init; }

        /* The area for drag and drop at the right side. */
        public required Color DropZone { get; init; }

        /* The bar at the bottom of the main window, with the rating and the disclaimer. */
        public required Color FeedbackBar { get; init; }
        public required Color FeedbackText { get; init; }

        /* The box that offers a new version. */
        public required Color Info { get; init; }
        public required Color InfoText { get; init; }

        /* The colors of the XML view. */
        public required Color XmlElementName { get; init; }
        public required Color XmlAttributeName { get; init; }
        public required Color XmlAttributeValue { get; init; }
        public required Color XmlText { get; init; }

        /* The background of a search box that finds nothing. */
        public required Color NoMatch { get; init; }
    }

    /*
     * The appearance of the application: light, dark or blue.
     *
     * Initialize runs once in Program.Main, before the first window opens. Windows Forms
     * permits the change of the color mode (light or dark) only at that time. Thus a new
     * appearance applies after a restart of the program.
     *
     * The dark appearance uses the dark mode of Windows Forms: the system colors, the
     * scroll bars, the title bar and the standard controls become dark. The blue
     * appearance is a light appearance: Apply gives the windows blue colors, and a
     * renderer gives the menu the same colors.
     */
    internal static class Theme
    {
        public static ThemeChoice Choice { get; private set; } = ThemeChoice.Light;

        /* True if the dark appearance applies, also by the setting of Windows. */
        public static bool IsDark { get; private set; }

        public static bool IsBlue => Choice == ThemeChoice.Blue;

        /* True if the windows get colors that are not the colors of Windows: dark or blue. */
        public static bool IsColored => IsDark || IsBlue;

        /*
         * The colors of the active appearance. The field is null before Initialize; the
         * light colors apply then. A field initializer cannot give the light palette,
         * because the palettes come later in the class and are not ready at that time.
         */
        public static ThemePalette Colors => colors ?? LightPalette;

        private static ThemePalette? colors;

        public static ThemeChoice Parse(string? value)
        {
            return Enum.TryParse(value, ignoreCase: true, out ThemeChoice choice) && Enum.IsDefined(choice)
                ? choice
                : ThemeChoice.Light;
        }

        public static void Initialize(ThemeChoice choice)
        {
            Choice = choice;

            Application.SetColorMode(choice switch
            {
                ThemeChoice.Dark => SystemColorMode.Dark,
                ThemeChoice.System => SystemColorMode.System,
                _ => SystemColorMode.Classic
            });

            IsDark = Application.IsDarkModeEnabled;

            if (IsDark)
            {
                colors = DarkPalette;
            }
            else if (choice == ThemeChoice.Blue)
            {
                colors = BluePalette;
                ToolStripManager.Renderer = new ToolStripProfessionalRenderer(new BlueMenuColors());
            }
            else
            {
                colors = LightPalette;
            }
        }

        /*
         * Gives a window the colors of the appearance. The light appearance needs no
         * change. The method also follows the controls that come into the window later,
         * for example the tab of each document that opens.
         */
        public static void Apply(Form form)
        {
            if (!IsColored)
            {
                return;
            }

            if (IsBlue)
            {
                form.BackColor = Colors.Surface;
                form.ForeColor = Colors.Text;
                form.HandleCreated += (sender, e) => SetBlueTitleBar(form);
            }

            ApplyToTree(form);
        }

        private static void ApplyToTree(Control control)
        {
            ApplyToControl(control);
            control.ControlAdded += (sender, e) =>
            {
                if (e.Control != null)
                {
                    ApplyToTree(e.Control);
                }
            };

            foreach (Control child in control.Controls)
            {
                ApplyToTree(child);
            }
        }

        private static void ApplyToControl(Control control)
        {
            /*
             * A tab page with the visual style keeps the light background of the style,
             * also in the dark mode. The tab page then takes the color of the window.
             */
            if (control is TabPage page)
            {
                page.UseVisualStyleBackColor = false;
                page.BackColor = Colors.Surface;
                return;
            }

            if (IsDark)
            {
                ApplyDarkFixes(control);
                return;
            }

            if (IsBlue && Is(control.BackColor, KnownColor.Control))
            {
                /* A control that names the system color itself does not get the color of the window. */
                control.BackColor = Colors.Surface;
            }
        }

        /*
         * Corrects the controls that the dark mode of Windows Forms leaves partly light:
         *
         * - A text box with a 3D border gets a light frame. A single line is dark.
         * - A list view with groups shows the names of the groups in dark blue, which the
         *   user cannot read on the dark background. See DarkGroupHeaders.
         */
        private static void ApplyDarkFixes(Control control)
        {
            if (control is TextBoxBase box && box.BorderStyle == BorderStyle.Fixed3D)
            {
                box.BorderStyle = BorderStyle.FixedSingle;
            }

            if (control is ListView list)
            {
                DarkGroupHeaders.Attach(list);
            }
        }

        private static bool Is(Color color, KnownColor known)
        {
            return color.IsSystemColor && color.ToKnownColor() == known;
        }

        /*
         * The title bar of a blue window is blue too. Windows 11 knows the attributes for
         * the colors of the title bar; older versions of Windows ignore them.
         */
        private static void SetBlueTitleBar(Form form)
        {
            int caption = ColorTranslator.ToWin32(BlueTitleBar);
            int text = ColorTranslator.ToWin32(Color.White);

            _ = DwmSetWindowAttribute(form.Handle, DwmCaptionColor, ref caption, sizeof(int));
            _ = DwmSetWindowAttribute(form.Handle, DwmTextColor, ref text, sizeof(int));
        }

        private const int DwmCaptionColor = 35;
        private const int DwmTextColor = 36;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        private static readonly Color BlueTitleBar = Color.FromArgb(0x2D, 0x6C, 0xB5);

        private static readonly ThemePalette LightPalette = new ThemePalette
        {
            Surface = SystemColors.Control,
            Content = SystemColors.Window,
            Text = SystemColors.ControlText,
            SubtleText = SystemColors.GrayText,
            Link = SystemColors.HotTrack,
            Border = SystemColors.ControlDark,
            Hover = SystemColors.Control,
            Tab = SystemColors.Control,
            TabIconHover = SystemColors.ControlLight,
            ContentTitle = Color.Moccasin,
            OriginalTitle = Color.Lavender,
            TitleText = SystemColors.ControlText,
            XmlButton = Color.MediumSlateBlue,
            NeutralButton = Color.SlateGray,
            DropZone = SystemColors.ScrollBar,
            FeedbackBar = Color.PaleTurquoise,
            FeedbackText = Color.DimGray,
            Info = SystemColors.Info,
            InfoText = SystemColors.InfoText,
            XmlElementName = Color.Gray,
            XmlAttributeName = Color.FromArgb(255, 0, 0),
            XmlAttributeValue = Color.FromArgb(0, 0, 255),
            XmlText = Color.Black,
            NoMatch = Color.MistyRose
        };

        /*
         * In the dark mode, Windows Forms gives the system colors dark values. The fixed
         * colors are dark tints of the light colors, thus the areas keep their meaning.
         */
        private static readonly ThemePalette DarkPalette = new ThemePalette
        {
            Surface = SystemColors.Control,
            Content = SystemColors.Window,
            Text = SystemColors.ControlText,
            SubtleText = SystemColors.GrayText,
            Link = Color.FromArgb(0x8A, 0xB4, 0xF8),
            Border = Color.FromArgb(0x5F, 0x5F, 0x5F),
            Hover = Color.FromArgb(0x3A, 0x3A, 0x3A),
            Tab = Color.FromArgb(0x2D, 0x2D, 0x2D),
            TabIconHover = Color.FromArgb(0x4A, 0x4A, 0x4A),
            ContentTitle = Color.FromArgb(0x4E, 0x3F, 0x22),
            OriginalTitle = Color.FromArgb(0x35, 0x35, 0x52),
            TitleText = Color.FromArgb(0xF0, 0xF0, 0xF0),
            XmlButton = Color.FromArgb(0x5B, 0x4F, 0xC4),
            NeutralButton = Color.FromArgb(0x5A, 0x67, 0x78),
            DropZone = Color.FromArgb(0x33, 0x33, 0x33),
            FeedbackBar = Color.FromArgb(0x1E, 0x45, 0x48),
            FeedbackText = Color.FromArgb(0xB4, 0xB4, 0xB4),
            Info = Color.FromArgb(0x45, 0x3C, 0x1E),
            InfoText = Color.FromArgb(0xF0, 0xF0, 0xF0),
            XmlElementName = Color.FromArgb(0x9A, 0xA0, 0xA6),
            XmlAttributeName = Color.FromArgb(0xF2, 0x8B, 0x82),
            XmlAttributeValue = Color.FromArgb(0x8A, 0xB4, 0xF8),
            XmlText = Color.FromArgb(0xE8, 0xEA, 0xED),
            NoMatch = Color.FromArgb(0x5C, 0x2B, 0x2B)
        };

        /* A light appearance with blue tints: blue frames around white content. */
        private static readonly ThemePalette BluePalette = new ThemePalette
        {
            Surface = Color.FromArgb(0xDD, 0xE7, 0xF3),
            Content = Color.White,
            Text = Color.FromArgb(0x14, 0x21, 0x3D),
            SubtleText = Color.FromArgb(0x5B, 0x6B, 0x82),
            Link = Color.FromArgb(0x1F, 0x5A, 0xA6),
            Border = Color.FromArgb(0x8F, 0xA8, 0xC8),
            Hover = Color.FromArgb(0xE8, 0xF0, 0xFA),
            Tab = Color.FromArgb(0xEE, 0xF3, 0xFA),
            TabIconHover = Color.FromArgb(0xC2, 0xD7, 0xF0),
            ContentTitle = Color.FromArgb(0xC2, 0xD7, 0xF0),
            OriginalTitle = Color.FromArgb(0xD3, 0xDC, 0xF5),
            TitleText = Color.FromArgb(0x14, 0x21, 0x3D),
            XmlButton = BlueTitleBar,
            NeutralButton = Color.FromArgb(0x5C, 0x73, 0x91),
            DropZone = Color.FromArgb(0xC8, 0xD8, 0xEC),
            FeedbackBar = Color.FromArgb(0xBC, 0xD3, 0xEE),
            FeedbackText = Color.FromArgb(0x4A, 0x5A, 0x70),
            Info = Color.FromArgb(0xFF, 0xF8, 0xDC),
            InfoText = Color.FromArgb(0x14, 0x21, 0x3D),
            XmlElementName = Color.FromArgb(0x6B, 0x7A, 0x90),
            XmlAttributeName = Color.FromArgb(0xC6, 0x28, 0x28),
            XmlAttributeValue = Color.FromArgb(0x1F, 0x5A, 0xA6),
            XmlText = Color.FromArgb(0x14, 0x21, 0x3D),
            NoMatch = Color.MistyRose
        };

        /* The colors of the menu in the blue appearance. */
        private sealed class BlueMenuColors : ProfessionalColorTable
        {
            private static Color Bar => BluePalette.Surface;
            private static Color Selected => BluePalette.ContentTitle;
            private static Color Frame => BluePalette.Border;

            public override Color MenuStripGradientBegin => Bar;
            public override Color MenuStripGradientEnd => Bar;
            public override Color ToolStripDropDownBackground => Color.White;
            public override Color ImageMarginGradientBegin => Color.White;
            public override Color ImageMarginGradientMiddle => Color.White;
            public override Color ImageMarginGradientEnd => Color.White;
            public override Color MenuBorder => Frame;
            public override Color MenuItemBorder => Frame;
            public override Color MenuItemSelected => Selected;
            public override Color MenuItemSelectedGradientBegin => Selected;
            public override Color MenuItemSelectedGradientEnd => Selected;
            public override Color MenuItemPressedGradientBegin => Selected;
            public override Color MenuItemPressedGradientMiddle => Selected;
            public override Color MenuItemPressedGradientEnd => Selected;
            public override Color SeparatorDark => Frame;
            public override Color SeparatorLight => Color.White;
        }
    }
}
