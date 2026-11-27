using MudBlazor;

namespace ControlToner.Components.Layout;

/// <summary>Tema estilo iOS: grises del sistema, un solo acento (azul iOS), esquinas redondeadas y sombras suaves.</summary>
public static class Tema
{
    private static readonly string[] Fuente = ["Inter", "-apple-system", "BlinkMacSystemFont", "Segoe UI Variable Text", "Segoe UI", "system-ui", "sans-serif"];

    public static MudTheme Crear()
    {
        var sombras = new Shadow();
        var suaves = new[]
        {
            "none",
            "0 1px 2px rgba(0,0,0,.04), 0 1px 1px rgba(0,0,0,.03)",
            "0 2px 8px rgba(0,0,0,.05), 0 1px 2px rgba(0,0,0,.04)",
            "0 4px 16px rgba(0,0,0,.06), 0 1px 3px rgba(0,0,0,.04)",
            "0 8px 24px rgba(0,0,0,.08), 0 2px 6px rgba(0,0,0,.04)",
        };
        for (var i = 0; i < sombras.Elevation.Length; i++)
            sombras.Elevation[i] = suaves[Math.Min(i, suaves.Length - 1)];

        return new MudTheme
        {
            PaletteLight = new PaletteLight
            {
                Primary = "#007AFF",
                PrimaryContrastText = "#FFFFFF",
                Secondary = "#8E8E93",
                Tertiary = "#5856D6",
                Info = "#007AFF",
                Success = "#34C759",
                Warning = "#FF9500",
                Error = "#FF3B30",
                Dark = "#1C1C1E",
                Black = "#000000",
                Background = "#F2F2F7",
                BackgroundGray = "#E5E5EA",
                Surface = "#FFFFFF",
                AppbarBackground = "rgba(255,255,255,.72)",
                AppbarText = "#000000",
                DrawerBackground = "rgba(249,249,251,.78)",
                DrawerText = "#1C1C1E",
                DrawerIcon = "#007AFF",
                TextPrimary = "#000000",
                TextSecondary = "rgba(60,60,67,.62)",
                TextDisabled = "rgba(60,60,67,.3)",
                ActionDefault = "rgba(60,60,67,.62)",
                ActionDisabled = "rgba(60,60,67,.3)",
                ActionDisabledBackground = "rgba(120,120,128,.12)",
                LinesDefault = "rgba(60,60,67,.12)",
                LinesInputs = "rgba(60,60,67,.18)",
                TableLines = "rgba(60,60,67,.10)",
                TableHover = "rgba(0,122,255,.04)",
                TableStriped = "rgba(120,120,128,.04)",
                Divider = "rgba(60,60,67,.12)",
                DividerLight = "rgba(60,60,67,.06)",
                OverlayDark = "rgba(0,0,0,.28)",
                Skeleton = "rgba(120,120,128,.12)",
            },
            PaletteDark = new PaletteDark
            {
                Primary = "#0A84FF",
                PrimaryContrastText = "#FFFFFF",
                Secondary = "#8E8E93",
                Tertiary = "#5E5CE6",
                Info = "#0A84FF",
                Success = "#30D158",
                Warning = "#FF9F0A",
                Error = "#FF453A",
                Dark = "#000000",
                Black = "#000000",
                Background = "#000000",
                BackgroundGray = "#1C1C1E",
                Surface = "#1C1C1E",
                AppbarBackground = "rgba(28,28,30,.72)",
                AppbarText = "#FFFFFF",
                DrawerBackground = "rgba(22,22,24,.78)",
                DrawerText = "#FFFFFF",
                DrawerIcon = "#0A84FF",
                TextPrimary = "#FFFFFF",
                TextSecondary = "rgba(235,235,245,.6)",
                TextDisabled = "rgba(235,235,245,.3)",
                ActionDefault = "rgba(235,235,245,.6)",
                ActionDisabled = "rgba(235,235,245,.3)",
                ActionDisabledBackground = "rgba(120,120,128,.24)",
                LinesDefault = "rgba(84,84,88,.6)",
                LinesInputs = "rgba(84,84,88,.75)",
                TableLines = "rgba(84,84,88,.45)",
                TableHover = "rgba(10,132,255,.08)",
                TableStriped = "rgba(120,120,128,.08)",
                Divider = "rgba(84,84,88,.6)",
                DividerLight = "rgba(84,84,88,.3)",
                OverlayDark = "rgba(0,0,0,.5)",
                Skeleton = "rgba(120,120,128,.24)",
            },
            Typography = new Typography
            {
                Default = new DefaultTypography { FontFamily = Fuente, FontSize = ".9375rem", LineHeight = "1.45", LetterSpacing = "-.01em" },
                H1 = new H1Typography { FontFamily = Fuente, FontSize = "2.125rem", FontWeight = "700", LetterSpacing = "-.025em", LineHeight = "1.15" },
                H2 = new H2Typography { FontFamily = Fuente, FontSize = "1.75rem", FontWeight = "700", LetterSpacing = "-.022em", LineHeight = "1.2" },
                H3 = new H3Typography { FontFamily = Fuente, FontSize = "1.375rem", FontWeight = "700", LetterSpacing = "-.02em", LineHeight = "1.25" },
                H4 = new H4Typography { FontFamily = Fuente, FontSize = "1.25rem", FontWeight = "600", LetterSpacing = "-.018em", LineHeight = "1.3" },
                H5 = new H5Typography { FontFamily = Fuente, FontSize = "1.0625rem", FontWeight = "600", LetterSpacing = "-.015em", LineHeight = "1.35" },
                H6 = new H6Typography { FontFamily = Fuente, FontSize = ".9375rem", FontWeight = "600", LetterSpacing = "-.01em", LineHeight = "1.4" },
                Subtitle1 = new Subtitle1Typography { FontFamily = Fuente, FontSize = ".9375rem", FontWeight = "500", LetterSpacing = "-.01em" },
                Subtitle2 = new Subtitle2Typography { FontFamily = Fuente, FontSize = ".8125rem", FontWeight = "600", LetterSpacing = "0" },
                Body1 = new Body1Typography { FontFamily = Fuente, FontSize = ".9375rem", LetterSpacing = "-.01em", LineHeight = "1.45" },
                Body2 = new Body2Typography { FontFamily = Fuente, FontSize = ".8125rem", LetterSpacing = "-.005em", LineHeight = "1.4" },
                Button = new ButtonTypography { FontFamily = Fuente, FontSize = ".9375rem", FontWeight = "600", LetterSpacing = "-.01em", TextTransform = "none" },
                Caption = new CaptionTypography { FontFamily = Fuente, FontSize = ".75rem", LetterSpacing = "0" },
                Overline = new OverlineTypography { FontFamily = Fuente, FontSize = ".6875rem", FontWeight = "600", LetterSpacing = ".06em" },
            },
            LayoutProperties = new LayoutProperties
            {
                DefaultBorderRadius = "12px",
                DrawerWidthLeft = "256px",
                AppbarHeight = "56px",
            },
            Shadows = sombras,
        };
    }
}
