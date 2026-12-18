using System;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

namespace RealmeBudsPortable
{
    public enum ThemePreference
    {
        SystemAuto = 0,
        Light = 1,
        Dark = 2
    }

    public sealed class ThemePalette
    {
        public bool IsDark;
        public Color WindowTop;
        public Color WindowMid;
        public Color WindowBottom;
        public Color SidebarBg;
        public Color SidebarBorder;
        public Color CardBg;
        public Color ElevatedBg;
        public Color ElevatedHover;
        public Color PopupBg;
        public Color BorderSubtle;
        public Color BorderHover;

        public Color TextPrimary;
        public Color TextSecondary;
        public Color TextDim;

        public Color Accent;
        public Color AccentHover;
        public Color AccentPressed;
        public Color AccentOnText;
        public Color AccentDim;

        public Color Green;
        public Color GreenDim;
        public Color Blue;
        public Color BlueDim;
        public Color Red;
        public Color RedDim;

        // Minimal scenic backdrop colors (inspired by layered twilight/garden hills)
        public Color SkyTop;
        public Color SkyHorizon;
        public Color SkyGlow;
        public Color HillFar;
        public Color HillMid;
        public Color HillNear;
        public Color Foliage;
    }

    public static class WpfTheme
    {
        public static bool ReadSystemIsDark()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val is int) return ((int)val) == 0;
                    }
                }
            }
            catch { }
            return false;
        }

        public static Color ReadSystemAccent()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AccentColor");
                        if (val is int)
                        {
                            uint abgr = unchecked((uint)(int)val);
                            byte r = (byte)(abgr & 0xFF);
                            byte g = (byte)((abgr >> 8) & 0xFF);
                            byte b = (byte)((abgr >> 16) & 0xFF);
                            return Color.FromRgb(r, g, b);
                        }
                    }
                }
            }
            catch { }
            return SystemParameters.WindowGlassColor;
        }

        private static Color Blend(Color a, Color b, double t)
        {
            byte r = (byte)Math.Max(0, Math.Min(255, a.R + (b.R - a.R) * t));
            byte g = (byte)Math.Max(0, Math.Min(255, a.G + (b.G - a.G) * t));
            byte bl = (byte)Math.Max(0, Math.Min(255, a.B + (b.B - a.B) * t));
            return Color.FromRgb(r, g, bl);
        }

        private static Color Alpha(Color c, byte a)
        {
            return Color.FromArgb(a, c.R, c.G, c.B);
        }

        private static bool IsLightColor(Color c)
        {
            double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
            return lum > 0.60;
        }

        public static ThemePalette BuildPalette(ThemePreference pref, bool useSystemAccent)
        {
            bool isDark = pref == ThemePreference.Dark || (pref == ThemePreference.SystemAuto && ReadSystemIsDark());
            Color sysAccent = ReadSystemAccent();

            if (isDark)
            {
                // Twilight plum / dusk peach scenic palette (from user's shared wallpaper), subtly harmonized with system accent
                Color scenicAccent = Color.FromRgb(236, 168, 152); // warm sunset peach-rose
                Color accent = useSystemAccent ? Blend(sysAccent, scenicAccent, 0.25) : scenicAccent;
                if (!IsLightColor(accent)) accent = Blend(accent, Colors.White, 0.28);

                Color skyTop = Blend(Color.FromRgb(22, 16, 36), sysAccent, useSystemAccent ? 0.08 : 0.0);
                Color skyHorizon = Blend(Color.FromRgb(94, 58, 78), sysAccent, useSystemAccent ? 0.10 : 0.0);

                return new ThemePalette
                {
                    IsDark = true,
                    WindowTop = skyTop,
                    WindowMid = Blend(skyTop, skyHorizon, 0.45),
                    WindowBottom = Color.FromRgb(18, 12, 30),
                    SidebarBg = Color.FromArgb(216, 18, 14, 29),
                    SidebarBorder = Color.FromArgb(140, 62, 48, 86),
                    CardBg = Color.FromArgb(204, 29, 23, 44),
                    ElevatedBg = Color.FromArgb(225, 42, 34, 62),
                    ElevatedHover = Color.FromArgb(235, 56, 46, 80),
                    PopupBg = Color.FromRgb(28, 22, 42),
                    BorderSubtle = Color.FromArgb(150, 74, 58, 102),
                    BorderHover = Color.FromArgb(200, 118, 94, 154),

                    TextPrimary = Color.FromRgb(246, 241, 252),
                    TextSecondary = Color.FromRgb(192, 178, 212),
                    TextDim = Color.FromRgb(136, 120, 160),

                    Accent = accent,
                    AccentHover = Blend(accent, Colors.White, 0.18),
                    AccentPressed = Blend(accent, Colors.Black, 0.15),
                    AccentOnText = IsLightColor(accent) ? Color.FromRgb(22, 15, 34) : Colors.White,
                    AccentDim = Alpha(accent, 44),

                    Green = Color.FromRgb(52, 211, 153),
                    GreenDim = Color.FromArgb(42, 16, 185, 129),
                    Blue = Color.FromRgb(125, 211, 252),
                    BlueDim = Color.FromArgb(42, 56, 189, 248),
                    Red = Color.FromRgb(248, 113, 113),
                    RedDim = Color.FromArgb(48, 239, 68, 68),

                    SkyTop = skyTop,
                    SkyHorizon = skyHorizon,
                    SkyGlow = Color.FromRgb(224, 169, 154),
                    HillFar = Color.FromArgb(125, 154, 124, 166),
                    HillMid = Color.FromArgb(145, 98, 72, 118),
                    HillNear = Color.FromArgb(170, 52, 34, 74),
                    Foliage = Color.FromArgb(195, 28, 17, 44)
                };
            }
            else
            {
                // Light Mode: soft pastel sunrise/garden mist palette inspired by the shared image + system accent
                Color scenicAccent = Color.FromRgb(118, 78, 146); // soft plum-violet
                Color accent = useSystemAccent ? Blend(sysAccent, scenicAccent, 0.18) : scenicAccent;
                if (IsLightColor(accent)) accent = Blend(accent, Color.FromRgb(40, 25, 65), 0.25);

                Color skyTop = Blend(Color.FromRgb(245, 242, 249), sysAccent, useSystemAccent ? 0.06 : 0.0);
                Color skyHorizon = Blend(Color.FromRgb(249, 232, 224), sysAccent, useSystemAccent ? 0.05 : 0.0);

                return new ThemePalette
                {
                    IsDark = false,
                    WindowTop = skyTop,
                    WindowMid = Blend(skyTop, skyHorizon, 0.5),
                    WindowBottom = Color.FromRgb(237, 231, 244),
                    SidebarBg = Color.FromArgb(214, 250, 248, 253),
                    SidebarBorder = Color.FromArgb(140, 212, 200, 226),
                    CardBg = Color.FromArgb(216, 255, 254, 255),
                    ElevatedBg = Color.FromArgb(230, 241, 236, 248),
                    ElevatedHover = Color.FromArgb(245, 229, 221, 240),
                    PopupBg = Color.FromRgb(252, 250, 255),
                    BorderSubtle = Color.FromArgb(170, 214, 203, 228),
                    BorderHover = Color.FromArgb(220, 176, 158, 200),

                    TextPrimary = Color.FromRgb(30, 24, 46),
                    TextSecondary = Color.FromRgb(96, 84, 120),
                    TextDim = Color.FromRgb(136, 124, 158),

                    Accent = accent,
                    AccentHover = Blend(accent, Colors.White, 0.14),
                    AccentPressed = Blend(accent, Colors.Black, 0.16),
                    AccentOnText = IsLightColor(accent) ? Color.FromRgb(26, 20, 40) : Colors.White,
                    AccentDim = Alpha(accent, 34),

                    Green = Color.FromRgb(13, 148, 106),
                    GreenDim = Color.FromArgb(30, 16, 185, 129),
                    Blue = Color.FromRgb(2, 132, 199),
                    BlueDim = Color.FromArgb(30, 14, 165, 233),
                    Red = Color.FromRgb(220, 38, 38),
                    RedDim = Color.FromArgb(28, 239, 68, 68),

                    SkyTop = skyTop,
                    SkyHorizon = skyHorizon,
                    SkyGlow = Color.FromRgb(252, 226, 208),
                    HillFar = Color.FromArgb(115, 206, 188, 218),
                    HillMid = Color.FromArgb(135, 182, 162, 198),
                    HillNear = Color.FromArgb(145, 152, 136, 176),
                    Foliage = Color.FromArgb(150, 128, 118, 156)
                };
            }
        }

        public static void ApplyPalette(ResourceDictionary res, ThemePalette p)
        {
            SetBrush(res, "BgCanvas", p.WindowTop);
            SetBrush(res, "BgSidebar", p.SidebarBg);
            SetBrush(res, "SidebarBorder", p.SidebarBorder);
            SetBrush(res, "BgCard", p.CardBg);
            SetBrush(res, "BgElevated", p.ElevatedBg);
            SetBrush(res, "BgHover", p.ElevatedHover);
            SetBrush(res, "BgPopup", p.PopupBg);
            SetBrush(res, "BorderSubtle", p.BorderSubtle);
            SetBrush(res, "BorderHover", p.BorderHover);

            SetBrush(res, "TextPrimary", p.TextPrimary);
            SetBrush(res, "TextSecondary", p.TextSecondary);
            SetBrush(res, "TextDim", p.TextDim);

            SetBrush(res, "AccentBrush", p.Accent);
            SetBrush(res, "AccentHoverBrush", p.AccentHover);
            SetBrush(res, "AccentPressedBrush", p.AccentPressed);
            SetBrush(res, "AccentOnTextBrush", p.AccentOnText);
            SetBrush(res, "AccentDimBrush", p.AccentDim);

            SetBrush(res, "GreenBrush", p.Green);
            SetBrush(res, "GreenDimBrush", p.GreenDim);
            SetBrush(res, "BlueBrush", p.Blue);
            SetBrush(res, "BlueDimBrush", p.BlueDim);
            SetBrush(res, "RedBrush", p.Red);
            SetBrush(res, "RedDimBrush", p.RedDim);

            SetBrush(res, "ScrollThumb", p.IsDark ? Color.FromArgb(160, 112, 92, 144) : Color.FromArgb(140, 160, 146, 184));
            SetBrush(res, "ScrollThumbHover", p.IsDark ? Color.FromArgb(210, 148, 122, 186) : Color.FromArgb(200, 124, 108, 152));
            SetBrush(res, "InputBg", p.IsDark ? Color.FromArgb(215, 22, 17, 34) : Color.FromArgb(245, 255, 255, 255));
            SetBrush(res, "SegmentBg", p.IsDark ? Color.FromArgb(190, 16, 12, 26) : Color.FromArgb(200, 232, 226, 240));
            SetBrush(res, "SliderTrack", p.IsDark ? Color.FromArgb(180, 62, 50, 88) : Color.FromArgb(180, 206, 196, 222));
            SetBrush(res, "ThumbFill", p.IsDark ? Color.FromRgb(248, 244, 252) : Color.FromRgb(255, 255, 255));
            SetBrush(res, "RowBg", p.IsDark ? Color.FromArgb(185, 36, 29, 54) : Color.FromArgb(195, 246, 243, 251));
            SetBrush(res, "RowHoverBg", p.IsDark ? Color.FromArgb(215, 48, 39, 72) : Color.FromArgb(230, 236, 230, 246));
        }

        private static void SetBrush(ResourceDictionary res, string key, Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            res[key] = b;
        }

        public static ResourceDictionary CreateResources(ThemePalette initial)
        {
            string xaml = @"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">

    <!-- Slim Dynamic ScrollBar -->
    <Style TargetType=""ScrollBar"">
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Width"" Value=""8""/>
        <Setter Property=""MinWidth"" Value=""8""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""ScrollBar"">
                    <Grid Background=""Transparent"">
                        <Track x:Name=""PART_Track"" IsDirectionReversed=""True"">
                            <Track.Thumb>
                                <Thumb>
                                    <Thumb.Template>
                                        <ControlTemplate TargetType=""Thumb"">
                                            <Border x:Name=""bd"" Background=""{DynamicResource ScrollThumb}"" CornerRadius=""4"" Margin=""1,2""/>
                                            <ControlTemplate.Triggers>
                                                <Trigger Property=""IsMouseOver"" Value=""True"">
                                                    <Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource ScrollThumbHover}""/>
                                                </Trigger>
                                            </ControlTemplate.Triggers>
                                        </ControlTemplate>
                                    </Thumb.Template>
                                </Thumb>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Primary Accent Button -->
    <Style x:Key=""PrimaryButton"" TargetType=""Button"">
        <Setter Property=""Background"" Value=""{DynamicResource AccentBrush}""/>
        <Setter Property=""Foreground"" Value=""{DynamicResource AccentOnTextBrush}""/>
        <Setter Property=""FontWeight"" Value=""SemiBold""/>
        <Setter Property=""FontSize"" Value=""13""/>
        <Setter Property=""Padding"" Value=""16,8""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""BorderThickness"" Value=""0""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""Button"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""9"" Padding=""{TemplateBinding Padding}"">
                        <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource AccentHoverBrush}""/>
                        </Trigger>
                        <Trigger Property=""IsPressed"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource AccentPressedBrush}""/>
                        </Trigger>
                        <Trigger Property=""IsEnabled"" Value=""False"">
                            <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.42""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Secondary Button -->
    <Style x:Key=""SecondaryButton"" TargetType=""Button"">
        <Setter Property=""Background"" Value=""{DynamicResource BgElevated}""/>
        <Setter Property=""Foreground"" Value=""{DynamicResource TextPrimary}""/>
        <Setter Property=""BorderBrush"" Value=""{DynamicResource BorderSubtle}""/>
        <Setter Property=""BorderThickness"" Value=""1""/>
        <Setter Property=""FontSize"" Value=""13""/>
        <Setter Property=""Padding"" Value=""14,8""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""Button"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""1"" CornerRadius=""9"" Padding=""{TemplateBinding Padding}"">
                        <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource BgHover}""/>
                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""{DynamicResource BorderHover}""/>
                        </Trigger>
                        <Trigger Property=""IsEnabled"" Value=""False"">
                            <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.42""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Danger Button -->
    <Style x:Key=""DangerButton"" TargetType=""Button"">
        <Setter Property=""Background"" Value=""{DynamicResource RedDimBrush}""/>
        <Setter Property=""Foreground"" Value=""{DynamicResource RedBrush}""/>
        <Setter Property=""BorderBrush"" Value=""{DynamicResource RedBrush}""/>
        <Setter Property=""FontSize"" Value=""13""/>
        <Setter Property=""FontWeight"" Value=""SemiBold""/>
        <Setter Property=""Padding"" Value=""14,8""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""Button"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""1"" CornerRadius=""9"" Padding=""{TemplateBinding Padding}"">
                        <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.88""/>
                        </Trigger>
                        <Trigger Property=""IsEnabled"" Value=""False"">
                            <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.42""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Pill ToggleSwitch -->
    <Style x:Key=""ToggleSwitch"" TargetType=""CheckBox"">
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""CheckBox"">
                    <Grid Width=""46"" Height=""24"">
                        <Border x:Name=""track"" Background=""{DynamicResource SliderTrack}"" CornerRadius=""12""/>
                        <Border x:Name=""thumb"" Width=""18"" Height=""18"" CornerRadius=""9"" Background=""{DynamicResource ThumbFill}"" HorizontalAlignment=""Left"" Margin=""3,0,0,0""/>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsChecked"" Value=""True"">
                            <Setter TargetName=""track"" Property=""Background"" Value=""{DynamicResource AccentBrush}""/>
                            <Setter TargetName=""thumb"" Property=""Background"" Value=""{DynamicResource AccentOnTextBrush}""/>
                            <Setter TargetName=""thumb"" Property=""HorizontalAlignment"" Value=""Right""/>
                            <Setter TargetName=""thumb"" Property=""Margin"" Value=""0,0,3,0""/>
                        </Trigger>
                        <Trigger Property=""IsEnabled"" Value=""False"">
                            <Setter Property=""Opacity"" Value=""0.45""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Pill Chip -->
    <Style x:Key=""PillChip"" TargetType=""CheckBox"">
        <Setter Property=""Foreground"" Value=""{DynamicResource TextSecondary}""/>
        <Setter Property=""FontSize"" Value=""12.5""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Padding"" Value=""14,7""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""CheckBox"">
                    <Border x:Name=""bd"" Background=""{DynamicResource BgElevated}"" BorderBrush=""{DynamicResource BorderSubtle}"" BorderThickness=""1"" CornerRadius=""16"" Padding=""{TemplateBinding Padding}"">
                        <StackPanel Orientation=""Horizontal"">
                            <TextBlock x:Name=""chk"" Text=""✓ "" Visibility=""Collapsed"" Foreground=""{DynamicResource AccentBrush}"" FontWeight=""Bold""/>
                            <ContentPresenter VerticalAlignment=""Center""/>
                        </StackPanel>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsChecked"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource AccentDimBrush}""/>
                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""{DynamicResource AccentBrush}""/>
                            <Setter TargetName=""chk"" Property=""Visibility"" Value=""Visible""/>
                            <Setter Property=""Foreground"" Value=""{DynamicResource AccentBrush}""/>
                            <Setter Property=""FontWeight"" Value=""SemiBold""/>
                        </Trigger>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""{DynamicResource BorderHover}""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Dynamic TextBox -->
    <Style x:Key=""DarkTextBox"" TargetType=""TextBox"">
        <Setter Property=""Background"" Value=""{DynamicResource InputBg}""/>
        <Setter Property=""Foreground"" Value=""{DynamicResource TextPrimary}""/>
        <Setter Property=""CaretBrush"" Value=""{DynamicResource AccentBrush}""/>
        <Setter Property=""BorderBrush"" Value=""{DynamicResource BorderSubtle}""/>
        <Setter Property=""BorderThickness"" Value=""1""/>
        <Setter Property=""Padding"" Value=""10,6""/>
        <Setter Property=""FontSize"" Value=""13""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""TextBox"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""1"" CornerRadius=""8"">
                        <ScrollViewer x:Name=""PART_ContentHost"" Margin=""2""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsKeyboardFocused"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""{DynamicResource AccentBrush}""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Dynamic ComboBox -->
    <Style TargetType=""ComboBoxItem"">
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Foreground"" Value=""{DynamicResource TextPrimary}""/>
        <Setter Property=""Padding"" Value=""10,7""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""ComboBoxItem"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" Padding=""{TemplateBinding Padding}"" CornerRadius=""6"" Margin=""3,1"">
                        <ContentPresenter/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsHighlighted"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource BgHover}""/>
                        </Trigger>
                        <Trigger Property=""IsSelected"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource AccentDimBrush}""/>
                            <Setter Property=""Foreground"" Value=""{DynamicResource AccentBrush}""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType=""ComboBox"">
        <Setter Property=""Background"" Value=""{DynamicResource BgElevated}""/>
        <Setter Property=""Foreground"" Value=""{DynamicResource TextPrimary}""/>
        <Setter Property=""BorderBrush"" Value=""{DynamicResource BorderSubtle}""/>
        <Setter Property=""FontSize"" Value=""12.5""/>
        <Setter Property=""Padding"" Value=""10,6""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""ComboBox"">
                    <Grid>
                        <ToggleButton x:Name=""ToggleButton"" Focusable=""False""
                                      IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}""
                                      ClickMode=""Press"">
                            <ToggleButton.Template>
                                <ControlTemplate TargetType=""ToggleButton"">
                                    <Border x:Name=""bd"" Background=""{DynamicResource BgElevated}"" BorderBrush=""{DynamicResource BorderSubtle}"" BorderThickness=""1"" CornerRadius=""8"">
                                        <Grid>
                                            <Grid.ColumnDefinitions>
                                                <ColumnDefinition Width=""*""/>
                                                <ColumnDefinition Width=""28""/>
                                            </Grid.ColumnDefinitions>
                                            <Path Grid.Column=""1"" Data=""M 0 0 L 4 4 L 8 0"" Stroke=""{DynamicResource TextSecondary}"" StrokeThickness=""1.6"" HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                                        </Grid>
                                    </Border>
                                    <ControlTemplate.Triggers>
                                        <Trigger Property=""IsMouseOver"" Value=""True"">
                                            <Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource BgHover}""/>
                                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""{DynamicResource BorderHover}""/>
                                        </Trigger>
                                    </ControlTemplate.Triggers>
                                </ControlTemplate>
                            </ToggleButton.Template>
                        </ToggleButton>
                        <ContentPresenter IsHitTestVisible=""False""
                                          Content=""{TemplateBinding SelectionBoxItem}""
                                          ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}""
                                          Margin=""11,0,30,0"" VerticalAlignment=""Center"" HorizontalAlignment=""Left""/>
                        <Popup x:Name=""Popup"" Placement=""Bottom"" IsOpen=""{TemplateBinding IsDropDownOpen}"" AllowsTransparency=""True"" Focusable=""False"" PopupAnimation=""Slide"">
                            <Border x:Name=""DropDownBorder"" MinWidth=""{TemplateBinding ActualWidth}"" MaxHeight=""260""
                                    Background=""{DynamicResource BgPopup}"" BorderBrush=""{DynamicResource BorderSubtle}"" BorderThickness=""1"" CornerRadius=""9"" Margin=""0,4,0,0"" Padding=""2,4"">
                                <ScrollViewer VerticalScrollBarVisibility=""Auto"">
                                    <StackPanel IsItemsHost=""True""/>
                                </ScrollViewer>
                            </Border>
                        </Popup>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Sleek Horizontal Slider -->
    <Style x:Key=""DarkSlider"" TargetType=""Slider"">
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Height"" Value=""26""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""Slider"">
                    <Grid VerticalAlignment=""Center"">
                        <Border Background=""{DynamicResource SliderTrack}"" Height=""5"" CornerRadius=""2.5"" VerticalAlignment=""Center""/>
                        <Track x:Name=""PART_Track"">
                            <Track.DecreaseRepeatButton>
                                <RepeatButton Command=""Slider.DecreaseLarge"">
                                    <RepeatButton.Template>
                                        <ControlTemplate TargetType=""RepeatButton"">
                                            <Border Background=""{DynamicResource AccentBrush}"" Height=""5"" CornerRadius=""2.5"" VerticalAlignment=""Center""/>
                                        </ControlTemplate>
                                    </RepeatButton.Template>
                                </RepeatButton>
                            </Track.DecreaseRepeatButton>
                            <Track.IncreaseRepeatButton>
                                <RepeatButton Command=""Slider.IncreaseLarge"">
                                    <RepeatButton.Template>
                                        <ControlTemplate TargetType=""RepeatButton"">
                                            <Border Background=""Transparent"" Height=""14""/>
                                        </ControlTemplate>
                                    </RepeatButton.Template>
                                </RepeatButton>
                            </Track.IncreaseRepeatButton>
                            <Track.Thumb>
                                <Thumb>
                                    <Thumb.Template>
                                        <ControlTemplate TargetType=""Thumb"">
                                            <Ellipse x:Name=""th"" Width=""16"" Height=""16"" Fill=""{DynamicResource ThumbFill}"" Stroke=""{DynamicResource AccentBrush}"" StrokeThickness=""2.5""/>
                                            <ControlTemplate.Triggers>
                                                <Trigger Property=""IsMouseOver"" Value=""True"">
                                                    <Setter TargetName=""th"" Property=""Width"" Value=""18""/>
                                                    <Setter TargetName=""th"" Property=""Height"" Value=""18""/>
                                                </Trigger>
                                            </ControlTemplate.Triggers>
                                        </ControlTemplate>
                                    </Thumb.Template>
                                </Thumb>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <!-- Sleek Vertical EQ Slider -->
    <Style x:Key=""DarkVerticalSlider"" TargetType=""Slider"">
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Width"" Value=""28""/>
        <Setter Property=""Orientation"" Value=""Vertical""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""Slider"">
                    <Grid HorizontalAlignment=""Center"">
                        <Border Background=""{DynamicResource SliderTrack}"" Width=""5"" CornerRadius=""2.5"" HorizontalAlignment=""Center""/>
                        <Track x:Name=""PART_Track"">
                            <Track.DecreaseRepeatButton>
                                <RepeatButton Command=""Slider.DecreaseLarge"">
                                    <RepeatButton.Template>
                                        <ControlTemplate TargetType=""RepeatButton"">
                                            <Border Background=""{DynamicResource AccentBrush}"" Width=""5"" CornerRadius=""2.5"" HorizontalAlignment=""Center""/>
                                        </ControlTemplate>
                                    </RepeatButton.Template>
                                </RepeatButton>
                            </Track.DecreaseRepeatButton>
                            <Track.IncreaseRepeatButton>
                                <RepeatButton Command=""Slider.IncreaseLarge"">
                                    <RepeatButton.Template>
                                        <ControlTemplate TargetType=""RepeatButton"">
                                            <Border Background=""Transparent"" Width=""14""/>
                                        </ControlTemplate>
                                    </RepeatButton.Template>
                                </RepeatButton>
                            </Track.IncreaseRepeatButton>
                            <Track.Thumb>
                                <Thumb>
                                    <Thumb.Template>
                                        <ControlTemplate TargetType=""Thumb"">
                                            <Ellipse x:Name=""th"" Width=""15"" Height=""15"" Fill=""{DynamicResource ThumbFill}"" Stroke=""{DynamicResource AccentBrush}"" StrokeThickness=""2.5""/>
                                            <ControlTemplate.Triggers>
                                                <Trigger Property=""IsMouseOver"" Value=""True"">
                                                    <Setter TargetName=""th"" Property=""Width"" Value=""17""/>
                                                    <Setter TargetName=""th"" Property=""Height"" Value=""17""/>
                                                </Trigger>
                                            </ControlTemplate.Triggers>
                                        </ControlTemplate>
                                    </Thumb.Template>
                                </Thumb>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

</ResourceDictionary>";
            var rd = (ResourceDictionary)XamlReader.Parse(xaml);
            ApplyPalette(rd, initial);
            return rd;
        }
    }
}
