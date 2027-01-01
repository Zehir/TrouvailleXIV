namespace TrouvailleXIV.Localization;

/// <summary>
/// The texts of the framer's kits collection. Same rules as Loc.Strings.cs.
///
/// What an entry that is not a kit is: an element of a portrait or of an adventurer plate, named
/// as the editors of the game name their tabs. Two elements of the two editors share a name
/// (Accent) and one is named after the other (the Portrait Frame of a plate), so each says which
/// of the two it belongs to. The Japanese names already do.
/// </summary>
public static partial class Loc
{
    // Elements of a portrait.

    public static string PortraitBackground => T("Portrait: Background", "Portrait : Arrière-plan", "Portrait: Hintergrund", "ポートレートの背景");

    public static string PortraitFrame => T("Portrait: Frame", "Portrait : Cadre", "Portrait: Rahmen", "ポートレートの飾り枠");

    public static string PortraitAccent => T("Portrait: Accent", "Portrait : Décoration", "Portrait: Verzierung", "ポートレートの装飾");

    public static string PortraitPose => T("Portrait: Pose", "Portrait : Pose", "Portrait: Pose und Bewegung", "ポートレートのモーション");

    public static string PortraitExpression => T("Portrait: Expression", "Portrait : Expression", "Portrait: Gesichtsausdruck", "ポートレートの表情");

    // Elements of an adventurer plate.

    public static string PlateBase => T("Plate: Base Plate", "Carte : Carte de base", "Pass: Grundpass", "プレートの下地");

    public static string PlateBacking => T("Plate: Backing", "Carte : Motif arrière", "Pass: Rückseite", "プレートの裏模様");

    public static string PlatePatternOverlay => T("Plate: Pattern Overlay", "Carte : Motif", "Pass: Muster", "プレートの模様");

    public static string PlatePortraitFrame => T("Plate: Portrait Frame", "Carte : Cadre du portrait", "Pass: Portraitrahmen", "ポートレートの額縁");

    public static string PlateFrame => T("Plate: Plate Frame", "Carte : Bordure de la carte", "Pass: Passrahmen", "プレートの額装");

    public static string PlateAccent => T("Plate: Accent", "Carte : Décoration", "Pass: Verzierung", "プレートの装飾");

    public static string PlateTopBorder => T("Plate: Top Border", "Carte : En-tête", "Pass: Oberer Rand", "プレートの上部飾り");

    public static string PlateBottomBorder => T("Plate: Bottom Border", "Carte : Pied", "Pass: Unterer Rand", "プレートの下部飾り");

    /// <summary>One design that is both the top and the bottom border.</summary>
    public static string PlateBorders => T("Plate: Top and Bottom Border", "Carte : En-tête et pied", "Pass: Oberer und unterer Rand", "プレートの上部・下部飾り");

    /// <summary>A plate element of a component the plugin does not know.</summary>
    public static string PlateElement => T("Adventurer Plate", "Carte de personnage", "Abenteurerpass", "アドベンチャラープレート");
}
