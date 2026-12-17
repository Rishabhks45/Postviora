using MudBlazor;

namespace Postviora.Client.Common.Theme;

public static class PostvioraTheme
{
    public static MudTheme Default => new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#0866df",             // Blue-600
            PrimaryDarken = "#0757be",       // Blue-700
            Secondary = "#64748b",           // Slate-500
            Background = "#f0f2f5",          // Soft modern SaaS background
            AppbarBackground = "#ffffff",    // Clean white navbar
            AppbarText = "#0f172a",          // Slate-900
            Surface = "#ffffff",             // Pure white cards & dialogs
            DrawerBackground = "#f0f2f5",    // Deep dark navy sidebar
            DrawerText = "#2e3644",          // Slate-400
            DrawerIcon = "#2e3644",          // Slate-400
            Dark = "#0f172a",                // Slate-900
            TableHover = "#f0f2f5",          // Subtle row hover
            LinesDefault = "#e2e8f0",        // Crisp 1px border
            ActionDefault = "#64748b",
            Success = "#16a34a",
            Warning = "#eab308",
            Error = "#dc2626",
            Info = "#0ea5e9"
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "10px",
            AppbarHeight = "60px",
            DrawerWidthLeft = "232px"
        },
        Typography = new Typography
        {
            Default = new DefaultTypography
            {
                FontFamily = ["Inter", "-apple-system", "BlinkMacSystemFont", "Segoe UI", "Roboto", "sans-serif"],
                FontSize = "0.8125rem",
                LineHeight = "1.45"
            },
            Button = new ButtonTypography
            {
                FontFamily = ["Inter", "-apple-system", "BlinkMacSystemFont", "Segoe UI", "Roboto", "sans-serif"],
                FontSize = "0.8125rem",
                FontWeight = "500",
                TextTransform = "none"
            },
            H5 = new H5Typography
            {
                FontFamily = ["Inter", "sans-serif"],
                FontSize = "1.25rem",
                FontWeight = "700"
            },
            H6 = new H6Typography
            {
                FontFamily = ["Inter", "sans-serif"],
                FontSize = "0.9375rem",
                FontWeight = "600"
            },
            Body2 = new Body2Typography
            {
                FontFamily = ["Inter", "sans-serif"],
                FontSize = "0.8125rem",
                LineHeight = "1.4"
            },
            Caption = new CaptionTypography
            {
                FontFamily = ["Inter", "sans-serif"],
                FontSize = "0.75rem",
                LineHeight = "1.3"
            }
        }
    };
}
