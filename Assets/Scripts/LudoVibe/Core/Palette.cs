using UnityEngine;

namespace LudoVibe
{
    /// <summary>
    /// Single source of truth for every color in Ludo Vibe (Art Bible).
    /// All UI, boards, tokens, dice, arenas, and VFX sample from this palette.
    /// </summary>
    public static class Palette
    {
        public static Color Hex(string hex, float alpha = 1f)
        {
            if (ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c))
            {
                c.a = alpha;
                return c;
            }
            return new Color(0.09f, 0.49f, 0.99f, alpha);
        }

        // Core brand & backgrounds
        public static readonly Color StageDark     = Hex("#040D22");
        public static readonly Color DeepNavy      = Hex("#081C4A");
        public static readonly Color DarkBg        = Hex("#133E8D");
        public static readonly Color PrimaryBlue   = Hex("#177DFC");
        public static readonly Color NeonBlue      = Hex("#48C2FF");
        public static readonly Color SkyBorder     = Hex("#82DAFF");
        public static readonly Color NavyPanel     = Hex("#061A46");
        public static readonly Color NavyPanelAlpha = Hex("#061A46", 0.86f);
        public static readonly Color ModalScrim    = Hex("#040C22", 0.90f);

        // Warm gold & cream
        public static readonly Color GoldBright    = Hex("#FFE629");
        public static readonly Color GoldYellow    = Hex("#FFA01C");
        public static readonly Color GoldDeep      = Hex("#B85200");
        public static readonly Color GoldSoft      = Hex("#FFF4A8");
        public static readonly Color BrightCream   = Hex("#FFEDC7");
        public static readonly Color WarmBrownText = Hex("#4A2005");
        public static readonly Color WarmSubText   = Hex("#7A4216");

        // Semantic & LiveOps
        public static readonly Color HighlightGreen = Hex("#23FB43");
        public static readonly Color ButtonGreenTop = Hex("#52FF4A");
        public static readonly Color ButtonGreenMid = Hex("#12C92E");
        public static readonly Color ButtonGreenBot = Hex("#067315");

        public static readonly Color HighlightRed   = Hex("#E82341");
        public static readonly Color ButtonRedTop   = Hex("#FF596E");
        public static readonly Color ButtonRedMid   = Hex("#E82341");
        public static readonly Color ButtonRedBot   = Hex("#8A0619");

        public static readonly Color OrangeTop      = Hex("#FF9942");
        public static readonly Color OrangeMid      = Hex("#F26311");
        public static readonly Color OrangeBot      = Hex("#9E3000");

        public static readonly Color PurpleTop      = Hex("#C74BFF");
        public static readonly Color PurpleMid      = Hex("#8E1DF0");
        public static readonly Color PurpleBot      = Hex("#47079E");

        public static readonly Color SilverTop      = Hex("#DCE4EE");
        public static readonly Color SilverMid      = Hex("#9BA8B8");
        public static readonly Color SilverBot      = Hex("#545F6E");

        // Text colors
        public static readonly Color TextLight      = Hex("#FFFFFF");
        public static readonly Color TextSoftBlue   = Hex("#B8DCFF");
        public static readonly Color TextGold       = Hex("#FFE46B");
        public static readonly Color TextOutline    = Hex("#0A1328");

        // Four Player Colors (Main, Light Highlight, Dark Shadow)
        public static readonly Color RedMain    = Hex("#E81726");
        public static readonly Color RedLight   = Hex("#FF6B74");
        public static readonly Color RedDark    = Hex("#940610");

        public static readonly Color GreenMain  = Hex("#08B51F");
        public static readonly Color GreenLight = Hex("#6BFF76");
        public static readonly Color GreenDark  = Hex("#036910");

        public static readonly Color YellowMain  = Hex("#FFB400");
        public static readonly Color YellowLight = Hex("#FFF066");
        public static readonly Color YellowDark  = Hex("#B36B00");

        public static readonly Color BlueMain   = Hex("#1189F5");
        public static readonly Color BlueLight  = Hex("#6FD0FF");
        public static readonly Color BlueDark   = Hex("#064C9E");

        // Board colors
        public static readonly Color BoardWhite      = Hex("#FFFFFF");
        public static readonly Color BoardBorder     = Hex("#101522");
        public static readonly Color BoardCellLine   = Hex("#283650");
        public static readonly Color NeutralStar     = Hex("#B8C2D1");
        public static readonly Color SnakePink       = Hex("#F59E9E");
        public static readonly Color SnakeCream      = Hex("#FFE6D4");
        public static readonly Color SnakeBorderGold = Hex("#FFD233");

        // Arena Themes (Lobby, Royal Blue, Crimson, Emerald)
        public static (Color center, Color mid, Color edge) GetArenaGradient(ArenaTheme theme)
        {
            switch (theme)
            {
                case ArenaTheme.Crimson:
                    return (Hex("#96171C"), Hex("#59090C"), Hex("#290305"));
                case ArenaTheme.Emerald:
                    return (Hex("#15752E"), Hex("#0B4419"), Hex("#041F0A"));
                default:
                    return (Hex("#1365C9"), Hex("#0A3980"), Hex("#051A42"));
            }
        }

        public static (Color center, Color mid, Color edge) LobbyGradient =>
            (Hex("#1B7DFF"), Hex("#1049B8"), Hex("#092261"));

        public static Color PlayerMain(PlayerColor c) => c switch
        {
            PlayerColor.Red => RedMain,
            PlayerColor.Green => GreenMain,
            PlayerColor.Yellow => YellowMain,
            PlayerColor.Blue => BlueMain,
            _ => RedMain
        };

        public static Color PlayerLight(PlayerColor c) => c switch
        {
            PlayerColor.Red => RedLight,
            PlayerColor.Green => GreenLight,
            PlayerColor.Yellow => YellowLight,
            PlayerColor.Blue => BlueLight,
            _ => RedLight
        };

        public static Color PlayerDark(PlayerColor c) => c switch
        {
            PlayerColor.Red => RedDark,
            PlayerColor.Green => GreenDark,
            PlayerColor.Yellow => YellowDark,
            PlayerColor.Blue => BlueDark,
            _ => RedDark
        };
    }
}
