using System;
using LuminaSupplemental.Excel.Model;
using TrouvailleXIV.Collectables;

namespace TrouvailleXIV.Localization;

/// <summary>
/// The translation table. Every text is given as T(English, French, German, Japanese).
/// To fix a translation, change it here; nothing else needs to follow.
///
/// Where the game has a term of its own (collection names, duty types, "Gold Saucer"...), the
/// text uses it. Expansion and place names are not in this table: they are read from the game.
///
/// Dalamud's default font has no glyph for some characters: keep to plain quotes and hyphens,
/// and avoid the French ligature "oe", typographic apostrophes and dashes.
/// </summary>
public static partial class Loc
{
    // ------------------------------------------------------------ plugin, settings

    public static string CommandHelp => T(
        "Open the TrouvailleXIV window.",
        "Ouvre la fenêtre de TrouvailleXIV.",
        "Öffnet das TrouvailleXIV-Fenster.",
        "TrouvailleXIVのウィンドウを開きます。");

    public static string Settings => T("Settings", "Paramètres", "Einstellungen", "設定");

    public static string CurrencyDisplay => T("Currencies", "Monnaies", "Währungen", "通貨");

    public static string CurrencyAsIcon => T("Icon", "Icône", "Symbol", "アイコン");

    public static string CurrencyAsName => T("Name", "Nom", "Name", "名前");

    public static string CurrencyAsBoth => T("Both", "Les deux", "Beides", "両方");

    public static string CurrencyDisplayHint => T(
        "How the currency of a price is shown. Hover an icon for its name.",
        "Comment la monnaie d'un prix est affichée. Survolez une icône pour voir son nom.",
        "Wie die Währung eines Preises angezeigt wird. Der Name erscheint beim Überfahren des Symbols.",
        "価格の通貨の表示方法。アイコンにカーソルを合わせると名前が表示されます。");

    // ------------------------------------------------------------ loading

    public static string Loading => T(
        "Loading collections...",
        "Chargement des collections...",
        "Sammlungen werden geladen...",
        "コレクションを読み込み中...");

    public static string LoadingFailed => T(
        "Could not load the collections. See /xllog for details.",
        "Impossible de charger les collections. Voir /xllog pour les détails.",
        "Die Sammlungen konnten nicht geladen werden. Details unter /xllog.",
        "コレクションを読み込めませんでした。詳細は /xllog で確認できます。");

    // ------------------------------------------------------------ context menu

    public static string CopyName => T("Copy name", "Copier le nom", "Namen kopieren", "名前をコピー");

    /// <summary>Summons the mount or the minion, when the character has it.</summary>
    public static string Summon => T("Summon", "Appeler", "Rufen", "呼び出す");

    /// <summary>Opens the Duty Finder of the game on the duty of the entry.</summary>
    public static string OpenInDutyFinder => T("Open in the Duty Finder", "Ouvrir dans l'outil de mission", "In der Inhaltssuche öffnen", "コンテンツファインダーで開く");
    public static string OpenInCraftingLog => T("Open in the Crafting Log", "Ouvrir dans le carnet d'artisanat", "Im Handwerker-Notizbuch öffnen", "製作手帳で開く");
    public static string OpenInAllaganTools => T("Open in Allagan Tools", "Ouvrir dans Allagan Tools", "In Allagan Tools öffnen", "Allagan Toolsで開く");
    /// <summary>GatherBuddy marks the node on the map, teleports near it and puts the gear on.</summary>
    public static string GatherWithGatherBuddy => T("Gather with GatherBuddy", "Récolter avec GatherBuddy", "Mit GatherBuddy sammeln", "GatherBuddyで採集");

    /// <summary>The badge of the header that opens the window of GatherBuddy: its name, as the plugin writes it.</summary>
    public static string GatherBuddyName => "GatherBuddy";
    public static string OpenGatherBuddy => T("Open GatherBuddy", "Ouvrir GatherBuddy", "GatherBuddy öffnen", "GatherBuddyを開く");

    /// <summary>Column header: when the item can be gathered, by GatherBuddy.</summary>
    public static string ColumnAvailability => T("Availability", "Disponibilité", "Verfügbarkeit", "出現時間");

    /// <summary>An item that can be gathered now, and for how long still: "Available (12 min left)".</summary>
    public static string AvailableFor(TimeSpan left) => T(
        $"Available ({TimeLeft(left)} left)",
        $"Disponible (encore {TimeLeft(left)})",
        $"Verfügbar (noch {TimeLeft(left)})",
        $"出現中（残り{TimeLeft(left)}）");

    /// <summary>An item that cannot be gathered now, and how long until it can: "In 3 h 20".</summary>
    public static string AvailableIn(TimeSpan wait) => T($"In {TimeLeft(wait)}", $"Dans {TimeLeft(wait)}", $"In {TimeLeft(wait)}", $"{TimeLeft(wait)}後");

    /// <summary>An item that can be gathered at any time.</summary>
    public static string AlwaysAvailable => T("Always available", "Toujours disponible", "Immer verfügbar", "常時");

    /// <summary>In the tooltip of a fish: what limits when it bites, as the fish guide of the game marks it.</summary>
    public static string FishRestricted(bool hours, bool weather) => hours && weather
        ? T("Bites at certain hours and in certain weather", "Mord à certaines heures et par certains temps", "Beißt nur zu bestimmten Zeiten und bei bestimmtem Wetter", "時間・天候限定")
        : hours
            ? T("Bites at certain hours", "Mord à certaines heures", "Beißt nur zu bestimmten Zeiten", "時間限定")
            : T("Bites in certain weather", "Mord par certains temps", "Beißt nur bei bestimmtem Wetter", "天候限定");

    /// <summary>
    /// A window of the real world, in the time of the computer: "14:20 - 14:43", with the day
    /// before it when it is not today, "Sat 14:20 - 14:43".
    /// </summary>
    public static string TimeRange(DateTimeOffset start, DateTimeOffset end)
    {
        var (from, to) = (start.ToLocalTime(), end.ToLocalTime());
        var day = from.Date == DateTimeOffset.Now.Date ? string.Empty : from.ToString("ddd ", Culture);
        return $"{day}{from:HH:mm} - {to:HH:mm}";
    }

    /// <summary>A length of time of the real world, to the minute: "12 min", "3 h 20", "2 d 5 h".</summary>
    private static string TimeLeft(TimeSpan span)
    {
        if (span < TimeSpan.FromMinutes(1))
            return T("< 1 min", "< 1 min", "< 1 Min.", "1分未満");

        var (days, hours, minutes) = ((int)span.TotalDays, span.Hours, span.Minutes);
        if (days > 0)
            return T($"{days} d {hours} h", $"{days} j {hours} h", $"{days} T. {hours} Std.", $"{days}日{hours}時間");

        return hours > 0
            ? T($"{hours} h {minutes:00}", $"{hours} h {minutes:00}", $"{hours} Std. {minutes:00}", $"{hours}時間{minutes:00}分")
            : T($"{minutes} min", $"{minutes} min", $"{minutes} Min.", $"{minutes}分");
    }

    public static string OpenVariantFinder => T("Open the V&C Dungeon Finder", "Ouvrir les donjons spéciaux", "Gewölbesuche öffnen", "特殊ダンジョン探索を開く");

    /// <summary>Writes a link to the unlocking item in the chat log, where only the player sees it.</summary>
    public static string LinkInChat => T("Link in chat", "Lier dans le chat", "Im Chat verlinken", "チャットにリンク");

    /// <summary>The tag of a quest the character has completed, in place of "owned".</summary>
    public static string QuestCompleted => T("Completed", "Terminée", "Abgeschlossen", "コンプリート");

    /// <summary>The tag of a quest the character has neither completed nor accepted, in place of "not owned".</summary>
    public static string QuestNotStarted => T("Not started", "Non commencée", "Nicht begonnen", "未受注");

    /// <summary>The tag of a quest that is in the journal of the character: accepted, not completed yet.</summary>
    public static string QuestInProgress => T("In progress", "En cours", "In Arbeit", "進行中");

    /// <summary>Opens the journal of the game on the quest of the entry.</summary>
    public static string OpenInJournal => T("Open in the journal", "Ouvrir dans le journal", "Im Tagebuch öffnen", "ジャーナルで開く");

    /// <summary>Writes a link to the quest of the entry in the chat log, where only the player sees it.</summary>
    public static string LinkQuestInChat => T("Link the quest in chat", "Lier la quête dans le chat", "Auftrag im Chat verlinken", "クエストをチャットにリンク");

    /// <summary>Puts the flag of the map where an NPC stands and opens the map: "Show on map: Vendor (9.8, 11.2)".</summary>
    public static string ShowOnMap(string npc) => T(
        $"Show on map: {npc}",
        $"Montrer sur la carte : {npc}",
        $"Auf der Karte zeigen: {npc}",
        $"マップに表示：{npc}");

    // ------------------------------------------------------------ top bar

    public static string SearchHint => T(
        "Search all collections...",
        "Rechercher dans toutes les collections...",
        "Alle Sammlungen durchsuchen...",
        "すべてのコレクションを検索...");

    public static string ShowAll => T("All", "Tous", "Alle", "すべて");

    public static string ShowOwned => T("Owned", "Obtenus", "Erhalten", "修得済み");

    public static string ShowMissing => T("Missing", "Manquants", "Fehlend", "未修得");

    /// <summary>The filter on where the character is: the zone, or the instance once in a duty.</summary>
    public static string Here => T("Here", "Ici", "Hier", "ここ");

    /// <summary>The same in the list of the Zone filter, with the name of that zone.</summary>
    public static string HereNamed(string zone) => T($"Here: {zone}", $"Ici : {zone}", $"Hier: {zone}", $"ここ：{zone}");

    public static string AllZones => T("All Zones", "Toutes les zones", "Alle Gebiete", "すべてのエリア");

    /// <summary>The zone filter when it keeps several of them.</summary>
    public static string ZoneCount(int count) => T($"Zones ({count})", $"Zones ({count})", $"Gebiete ({count})", $"エリア ({count})");

    /// <summary>The first level of the tree of the Zone filter: the regions of the world, then the kinds of duty.</summary>
    public static string ZoneGroupWorld => T("World", "Monde", "Welt", "フィールド");

    public static string ZoneGroupInstances => T("Instances", "Instances", "Instanzen", "インスタンス");

    /// <summary>The group of the zones the game files under no region and no kind of duty.</summary>
    public static string ZoneGroupOther => T("Other", "Autres", "Sonstige", "その他");

    public static string Reset => T("Reset", "Réinitialiser", "Zurücksetzen", "リセット");

    /// <summary>The list of the presets: the collection shown, the search and the filters, each kept under a name.</summary>
    public static string Presets => T("Presets", "Préréglages", "Voreinstellungen", "プリセット");

    public static string PresetsHint => T(
        "Keeps the collection shown, the search and the filters under a name.",
        "Garde la collection affichée, la recherche et les filtres sous un nom.",
        "Merkt sich die angezeigte Sammlung, die Suche und die Filter unter einem Namen.",
        "表示中のコレクション、検索、フィルターに名前を付けて保存します。");

    public static string PresetNameHint => T("Name of the preset", "Nom du préréglage", "Name der Voreinstellung", "プリセット名");

    public static string PresetSave => T("Save", "Enregistrer", "Speichern", "保存");

    /// <summary>The same button when a preset already has that name.</summary>
    public static string PresetReplace => T("Replace", "Remplacer", "Ersetzen", "上書き");

    public static string PresetDelete => T("Ctrl + click: delete this preset", "Ctrl + clic : supprimer ce préréglage", "Strg + Klick: diese Voreinstellung löschen", "Ctrl+クリック：このプリセットを削除");

    public static string AllSources => T("All Sources", "Toutes les sources", "Alle Quellen", "すべての入手方法");

    public static string AllExpansions => T("All Expansions", "Toutes les extensions", "Alle Erweiterungen", "すべての拡張パッケージ");

    /// <summary>The source filter when it keeps several of them.</summary>
    public static string SourceCount(int count) => T($"Sources ({count})", $"Sources ({count})", $"Quellen ({count})", $"入手方法 ({count})");

    /// <summary>The expansion filter when it keeps several of them.</summary>
    public static string ExpansionCount(int count) => T($"Expansions ({count})", $"Extensions ({count})", $"Erweiterungen ({count})", $"拡張パッケージ ({count})");

    public static string AllCurrencies => T("All Currencies", "Toutes les monnaies", "Alle Währungen", "すべての通貨");

    /// <summary>The group of the currency filter for the currencies proper: gil, MGP, seals, tomestones...</summary>
    public static string CurrencyGroupCurrencies => T("Currencies", "Devises", "Währungen", "通貨");

    /// <summary>The group of the currency filter for what a seasonal event trades.</summary>
    public static string CurrencyGroupSeasonal => T("Seasonal Events", "Événements saisonniers", "Saisonale Ereignisse", "シーズナルイベント");

    /// <summary>The group of the currency filter for every other item a shop takes: totems, materials...</summary>
    public static string CurrencyGroupItems => T("Exchange Items", "Objets d'échange", "Tauschgegenstände", "交換用アイテム");

    /// <summary>The currency filter when it keeps several of them.</summary>
    public static string CurrencyCount(int count) => T($"Currencies ({count})", $"Monnaies ({count})", $"Währungen ({count})", $"通貨 ({count})");

    /// <summary>Under the entries of a filter that takes several of them.</summary>
    public static string MultiSelectHint => T("Ctrl + click: select several", "Ctrl + clic : en choisir plusieurs", "Strg + Klick: mehrere auswählen", "Ctrl+クリック：複数選択");

    public static string AnyTradeability => T("Any Tradeability", "Échangeable ou non", "Handelbar oder nicht", "取引可否を問わない");

    public static string OnlyTradeable => T("Only Tradeable", "Échangeables seulement", "Nur handelbar", "取引可のみ");

    public static string OnlyUntradeable => T("Only Untradeable", "Non échangeables seulement", "Nur nicht handelbar", "取引不可のみ");

    public static string AllCollections => T("All Collections", "Toutes les collections", "Alle Sammlungen", "すべてのコレクション");

    public static string CollectionCount(int count) => T($"Collections ({count})", $"Collections ({count})", $"Sammlungen ({count})", $"コレクション ({count})");

    public static string AllCardTypes => T("All Types", "Tous les types", "Alle Typen", "すべてのタイプ");

    /// <summary>The type filter of a collection whose sections are types (the fish guide, the gathering log) when it keeps several of them.</summary>
    public static string TypeCount(int count) => T($"Types ({count})", $"Types ({count})", $"Typen ({count})", $"タイプ ({count})");

    public static string AllRarities => T("All Rarities", "Toutes les raretés", "Alle Seltenheiten", "すべてのレアリティ");

    public static string Exclude => T("Exclude", "Exclure", "Ausschließen", "除外");

    public static string ExcludeCount(int count) => $"{Exclude} ({count})";

    public static string ExcludePremium => T("Premium", "Payant", "Kostenpflichtig", "有料");

    public static string ExcludeTimeLimited => T("Time Limited", "Durée limitée", "Zeitlich begrenzt", "期間限定");

    /// <summary>What came with the first version of the game and went with it: the Legacy achievements.</summary>
    public static string ExcludeLegacy => "1.0";

    public static string ExcludeUnknownSource => T("Unknown source", "Source inconnue", "Unbekannte Quelle", "入手方法不明");

    public static string LogInHint => T(
        "Log in to see what you own.",
        "Connectez-vous pour voir ce que vous possédez.",
        "Logge dich ein, um deinen Besitz zu sehen.",
        "ログインすると修得状況が表示されます。");

    /// <summary>"Patch 7.2"; also used with "7.x" when an expansion has no name.</summary>
    public static string PatchNumber(string number) => T($"Patch {number}", $"Patch {number}", $"Patch {number}", $"パッチ{number}");

    public static string Stars(int stars) => T(
        stars == 1 ? "1 star" : $"{stars} stars",
        stars == 1 ? "1 étoile" : $"{stars} étoiles",
        stars == 1 ? "1 Stern" : $"{stars} Sterne",
        $"★{stars}");

    // ------------------------------------------------------------ sidebar and overview

    public static string Overview => T("Overview", "Vue d'ensemble", "Übersicht", "概要");

    public static string CountOwned(int count) => T($"{count} owned", $"{count} obtenus", $"{count} erhalten", $"修得済み {count}");

    public static string CountMissing(int count) => T($"{count} missing", $"{count} manquants", $"{count} fehlend", $"未修得 {count}");

    public static string ItemsInCollections(int items, int collections) => T(
        $"{items} items in {collections} collections",
        $"{items} objets dans {collections} collections",
        $"{items} Objekte in {collections} Sammlungen",
        $"{collections}種類のコレクション、合計{items}件");

    public static string ItemsMatchingFilters(int items) => T(
        $"{items} items match the search and filters. Progress is measured on those only.",
        $"{items} objets correspondent à la recherche et aux filtres. La progression ne porte que sur ceux-ci.",
        $"{items} Objekte entsprechen der Suche und den Filtern. Der Fortschritt bezieht sich nur auf diese.",
        $"検索とフィルターに一致するのは{items}件です。進行度はその範囲だけで計算されます。");

    // The cards at the top of the overview: a caption, a figure, a line of detail.

    public static string Progress => T("Progress", "Progression", "Fortschritt", "進行度");

    /// <summary>Under the number of missing items: "of 1950".</summary>
    public static string OutOf(int total) => T($"of {total}", $"sur {total}", $"von {total}", $"全{total}件");

    /// <summary>Caption of the number of collections with nothing left to find.</summary>
    public static string CompleteCollections => T("Complete", "Complètes", "Vollständig", "コンプリート");

    public static string CollectionsWord => T("collections", "collections", "Sammlungen", "コレクション");

    /// <summary>On the tile of a collection with nothing left to find.</summary>
    public static string Complete => T("Complete", "Complète", "Vollständig", "コンプリート");

    // ------------------------------------------------------------ one collection

    public static string CollectedCount(int owned, int total) => T(
        $"{owned}/{total} collected",
        $"{owned}/{total} obtenus",
        $"{owned}/{total} gesammelt",
        $"{owned}/{total} 修得済み");

    public static string CountShown(int count) => T($"{count} shown", $"{count} affichés", $"{count} angezeigt", $"{count}件表示");

    public static string ViewIcons => T("Icons", "Icônes", "Icons", "アイコン");

    public static string ViewTable => T("Table", "Tableau", "Tabelle", "一覧");

    public static string ViewMinimal => T("Minimal window: a small list to keep on the side of the screen", "Fenêtre minimale : une petite liste à garder sur le côté de l'écran", "Minimalfenster: eine kleine Liste für den Bildschirmrand", "ミニウィンドウ：画面の端に置ける小さなリスト");

    public static string MinimalNoCollection => T("Pick a collection", "Choisissez une collection", "Sammlung wählen", "コレクションを選択");

    public static string MinimalNoCollectionHint => T("Right-click the title bar to pick a collection.", "Clic droit sur la barre de titre pour choisir une collection.", "Rechtsklick auf die Titelleiste, um eine Sammlung zu wählen.", "タイトルバーを右クリックしてコレクションを選択してください。");

    public static string BackToMainWindow => T("Back to the main window\nRight-click the title bar for the collection and the filters", "Revenir à la fenêtre principale\nClic droit sur la barre de titre pour la collection et les filtres", "Zurück zum Hauptfenster\nRechtsklick auf die Titelleiste für Sammlung und Filter", "メインウィンドウに戻る\nタイトルバーを右クリックでコレクションとフィルター");


    public static string NothingMatches => T(
        "Nothing matches the search and filters.",
        "Rien ne correspond à la recherche et aux filtres.",
        "Nichts entspricht der Suche und den Filtern.",
        "検索とフィルターに一致するものはありません。");

    // Table columns.

    public static string ColumnName => T("Name", "Nom", "Name", "名前");

    public static string ColumnCardType => T("Type", "Type", "Typ", "タイプ");

    public static string ColumnRarity => T("Rarity", "Rareté", "Seltenheit", "レアリティ");

    public static string ColumnPatch => T("Patch", "Patch", "Patch", "パッチ");

    public static string ColumnSource => T("Source", "Source", "Quelle", "入手方法");

    public static string ColumnTradeable => T("Tradeable", "Échangeable", "Handelbar", "取引可");

    public static string ColumnWhere => T("Where", "Obtention", "Bezugsquelle", "入手先");

    // Tooltip.

    public static string Owned => T("Owned", "Obtenu", "Erhalten", "修得済み");

    /// <summary>The Owned column of what is earned little by little: it is not owned, it is done.</summary>
    public static string Completed => T("Completed", "Terminé", "Abgeschlossen", "達成済み");

    public static string NotOwned => T("Not owned", "Non obtenu", "Nicht erhalten", "未修得");

    public static string Tradeable => T("Tradeable", "Échangeable", "Handelbar", "取引可");

    public static string NoLongerObtainable => T("No longer obtainable", "Ne peut plus être obtenu", "Nicht mehr erhältlich", "現在入手不可");

    public static string TimeLimited => T("Time limited", "Durée limitée", "Zeitlich begrenzt", "期間限定");

    // ------------------------------------------------------------ collections

    public static string Collection(CollectionKind kind) => kind switch
    {
        CollectionKind.Mounts => T("Mounts", "Montures", "Reittiere", "マウント"),
        CollectionKind.Minions => T("Minions", "Mascottes", "Begleiter", "ミニオン"),
        CollectionKind.TripleTriadCards => T("Triple Triad Cards", "Cartes de Triple Triade", "Triple Triad-Karten", "トリプルトライアドカード"),
        CollectionKind.Emotes => T("Emotes", "Emotes", "Emotes", "エモート"),
        CollectionKind.Hairstyles => T("Hairstyles", "Coiffures", "Frisuren", "髪型"),
        CollectionKind.OrchestrionRolls => T("Orchestrion Rolls", "Rouleaux d'orchestrion", "Notenrollen", "オーケストリオン譜"),
        CollectionKind.FashionAccessories => T("Fashion Accessories", "Accessoires de mode", "Modeaccessoires", "ファッションアクセサリー"),
        CollectionKind.Glasses => T("Glasses", "Accessoires de visage", "Gesichtsaccessoires", "フェイスアクセサリー"),
        CollectionKind.Bardings => T("Bardings", "Bardes", "Rossharnische", "バード"),
        CollectionKind.FramerKits => T("Framer's Kits", "L'Art du portrait", "Portraitmaterialien", "ポートレート教材"),
        CollectionKind.TripleTriadNpcs => T("Triple Triad NPCs", "PNJ de Triple Triade", "Triple Triad-NPCs", "トリプルトライアドNPC"),
        CollectionKind.SightseeingLog => T("Sightseeing Log", "Carnet d'exploration", "Eorzea Incognita", "探検手帳"),
        CollectionKind.CraftingLog => T("Crafting Log", "Carnet d'artisanat", "Handwerker-Notizbuch", "製作手帳"),
        CollectionKind.GatheringLog => T("Gathering Log", "Carnet de récolte", "Sammler-Notizbuch", "採集手帳"),
        CollectionKind.FishingLog => T("Fishing Log", "Carnet de pêche", "Fischer-Notizbuch", "釣り手帳"),
        CollectionKind.FishGuide => T("Fish Guide", "Nomenclature", "Fischverzeichnis", "魚類図鑑"),
        CollectionKind.HuntingLog => T("Hunting Log", "Bestiaire", "Bestiarium", "討伐手帳"),
        CollectionKind.BeastmasterBestiary => T("Master's Bestiary", "Bestiaire de dresseur", "Bestienbuch des Bändigers", "魔獣図鑑"),
        CollectionKind.Duties => T("Duties", "Missions", "Inhalte", "コンテンツ"),
        CollectionKind.BlueMagic => T("Blue Magic Spellbook", "Grimoire de magie bleue", "Zauberbuch der Blaumagie", "青魔道書"),
        CollectionKind.AetherCurrents => T("Aether Currents", "Vents éthérés", "Windätherquellen", "風脈の泉"),
        CollectionKind.Quests => T("Quests", "Quêtes", "Aufträge", "クエスト"),
        CollectionKind.MasterRecipeBooks => T("Master Recipes", "Recettes expertes", "Meisterrezepte", "秘伝書"),
        CollectionKind.FolkloreBooks => T("Regional Folklore", "Légendes locales", "Folklore-Almanache", "伝承録"),
        CollectionKind.Aetherytes => T("Aetherytes", "Éthérites", "Ätheryten", "エーテライト"),
        CollectionKind.BozjaFieldNotes => T("Field Records", "Rapport du front bozjien", "Frontbericht", "戦果記録"),
        CollectionKind.EurekaLogosActions => T("Logos Actions", "Actions Logos", "Logos-Kommandos", "ロゴスアクション"),
        CollectionKind.PhantomJobs => T("Phantom Jobs", "Jobs de soutien", "Phantomjobs", "サポートジョブ"),
        CollectionKind.VariantDungeonRecords => T("Variant Dungeon Records", "Journaux d'exploration", "Erkundungsberichte", "探索記"),
        CollectionKind.AlliedSocieties => T("Allied Societies", "Peuples alliés", "Freundesvölker", "友好部族"),
        CollectionKind.CustomDeliveries => T("Custom Deliveries", "Commandes spéciales", "Wunschlieferungen", "お得意様取引"),
        CollectionKind.Coffers => T("Coffers", "Boîtes surprise", "Truhen", "宝箱"),
        CollectionKind.Achievements => T("Achievements", "Hauts faits", "Errungenschaften", "アチーブメント"),
        CollectionKind.Titles => T("Titles", "Titres", "Titel", "称号"),
        CollectionKind.All => T("Everything", "Tout", "Alles", "すべて"),
        _ => kind.ToString(),
    };

    public static string Group(CollectionGroup group) => group switch
    {
        CollectionGroup.Character => T("Character", "Personnage", "Charakter", "キャラクター"),
        CollectionGroup.TripleTriad => T("Triple Triad", "Triple Triade", "Triple Triad", "トリプルトライアド"),
        CollectionGroup.Exploration => T("Exploration", "Exploration", "Erkundung", "探検"),
        CollectionGroup.Combat => T("Combat", "Combat", "Kampf", "バトル"),
        CollectionGroup.FieldOperations => Group(SourceGroup.FieldOperations),
        CollectionGroup.Crafting => Group(SourceGroup.Crafting),
        _ => group.ToString(),
    };

    /// <summary>The type given to Triple Triad cards that have none.</summary>
    public static string CardTypeNormal => T("Normal", "Normal", "Normal", "ノーマル");

    /// <summary>The name given to the hairstyle of the Ceremony of Eternal Bonding, which no item names.</summary>
    public static string EternalBondingHairstyle => T("Eternal Bonding", "Lien éternel", "Ewiger Bund", "エターナルバンド");

    // ------------------------------------------------------------ sources

    public static string Source(SourceType type) => type switch
    {
        SourceType.Achievement => T("Achievement", "Haut fait", "Errungenschaft", "アチーブメント"),
        SourceType.Bozja => T("Bozja", "Bozja", "Bozja", "ボズヤ"),
        SourceType.CosmicExploration => T("Cosmic Exploration", "Exploration cosmique", "Kosmo-Erkundung", "コスモエクスプローラー"),
        SourceType.Coffer => T("Coffer", "Boîte surprise", "Truhe", "宝箱"),
        SourceType.IslandSanctuary => T("Island Sanctuary", "Félicité insulaire", "Inselparadies", "無人島開拓"),
        SourceType.Crafting => T("Crafting", "Artisanat", "Synthese", "製作"),
        SourceType.DeepDungeon => T("Deep Dungeon", "Donjon sans fond", "Tiefes Gewölbe", "ディープダンジョン"),
        SourceType.Dungeon => T("Dungeon", "Donjon", "Dungeon", "ダンジョン"),
        SourceType.Duty => T("Duty", "Mission", "Inhalt", "コンテンツ"),
        SourceType.Eureka => T("Eureka", "Eurêka", "Eureka", "エウレカ"),
        SourceType.Event => T("Event", "Événement", "Ereignis", "イベント"),
        SourceType.Fate => T("FATE", "ALÉA", "FATE", "F.A.T.E."),
        SourceType.GoldSaucer => T("Gold Saucer", "Gold Saucer", "Gold Saucer", "ゴールドソーサー"),
        SourceType.Hunts => T("Hunts", "Contrats de chasse", "Hohe Jagd", "モブハント"),
        SourceType.Monsters => T("Monsters", "Monstres", "Monster", "モンスター"),
        SourceType.OccultCrescent => T("Occult Crescent", "Île de Lunule", "Kreszentia", "クレセントアイル"),
        SourceType.Other => T("Other", "Autre", "Sonstiges", "その他"),
        SourceType.Premium => T("Premium", "Payant", "Kostenpflichtig", "有料"),
        SourceType.Purchase => T("Purchase", "Achat", "Kauf", "購入"),
        SourceType.PvP => T("PvP", "JcJ", "PvP", "PvP"),
        SourceType.Quest => T("Quest", "Quête", "Auftrag", "クエスト"),
        SourceType.Raid => T("Raid", "Raid", "Raid", "レイド"),
        SourceType.Skybuilders => T("Skybuilders", "Azurée", "Himmelsstadt", "蒼天街"),
        SourceType.TreasureHunt => T("Treasure Hunt", "Chasse aux trésors", "Schatzsuche", "トレジャーハント"),
        SourceType.Trial => T("Trial", "Défi", "Prüfung", "討伐・討滅戦"),
        SourceType.Venture => T("Venture", "Servant", "Unternehmung", "リテイナー"),
        SourceType.Voyages => T("Voyages", "Expéditions", "Erkundungen", "ボイジャー"),
        _ => T("Unknown", "Inconnu", "Unbekannt", "不明"),
    };

    /// <summary>The name of a group of the Source filter.</summary>
    public static string Group(SourceGroup group) => group switch
    {
        SourceGroup.Instances => T("Instances", "Instances", "Instanzen", "インスタンス"),
        SourceGroup.FieldOperations => T("Field Operations", "Opérations de terrain", "Feldexkursionen", "特殊フィールド探索"),
        SourceGroup.OpenWorld => T("Open World", "Monde ouvert", "Offene Welt", "フィールド"),
        SourceGroup.Crafting => T("Crafting & Gathering", "Artisanat et récolte", "Handwerk & Sammeln", "製作・採集"),
        _ => group.ToString(),
    };

    // Source details: where exactly an item comes from.

    public static string Gil(string amount) => T($"{amount} gil", $"{amount} gils", $"{amount} Gil", $"{amount}ギル");

    public static string WeeklyTournament => T("Weekly tournament", "Tournoi hebdomadaire", "Wöchentliches Turnier", "ウィークリートーナメント");

    public static string TripleTriadDuel => T("Triple Triad match", "Duel de Triple Triade", "Triple Triad-Partie", "トリプルトライアド対戦");

    public static string OnlineStore => T("Online Store", "Boutique en ligne", "Online Store", "オンラインストア");

    public static string RetainerVenture => T("Retainer venture", "Tâche de servant", "Gehilfen-Unternehmung", "リテイナーベンチャー");

    /// <summary>A share out of a hundred, with one decimal at most: "1.9%", "1,9 %" in French.</summary>
    public static string Percent(decimal share)
    {
        // The sign is added here: the one of the culture comes with a space the font does not have.
        var number = share.ToString("0.#", Culture);
        return T($"{number}%", $"{number} %", $"{number} %", $"{number}%");
    }

    public static string SubmarineVoyage => T("Submarine voyage", "Expédition de sous-marin", "Tauchbooterkundung", "潜水艦ボイジャー");

    public static string AirshipVoyage => T("Airship voyage", "Expédition d'aéronef", "Luftschifferkundung", "飛空艇ボイジャー");

    /// <summary>"Deep-sea Site: The Ivory Shoals (Rank 1)": the destinations of a voyage, after the map they are on.</summary>
    public static string Labelled(string label, string text) => T($"{label}: {text}", $"{label} : {text}", $"{label}: {text}", $"{label}: {text}");

    public static string DroppedBy(string monster) => T($"Dropped by {monster}", $"Butin : {monster}", $"Beute: {monster}", $"ドロップ: {monster}");

    public static string MonsterDrop => T("Monster drop", "Butin de monstre", "Monsterbeute", "モンスタードロップ");

    /// <summary>
    /// A coffer found in Eureka or the Occult Crescent: "Eureka Pagos (Gold coffer)". Without its
    /// place, which Location holds: "Gold coffer", "Treasure (Bronze coffer)".
    /// </summary>
    public static string FieldOpCoffer(FieldOpType type, FieldOpCofferType coffer, bool withPlace = true)
    {
        var place = type switch
        {
            FieldOpType.Pagos => Place(2462, "Eureka Pagos"),
            FieldOpType.Pyros => Place(2530, "Eureka Pyros"),
            FieldOpType.Hydatos => Place(2545, "Eureka Hydatos"),
            FieldOpType.OccultTreasure or FieldOpType.OccultPot or FieldOpType.OccultGoldenCoffer => Place(4932, "South Horn"),
            FieldOpType.OccultNorthHornTreasure or FieldOpType.OccultNorthHornPot or FieldOpType.OccultNorthHornGoldenCoffer => Place(5577, "North Horn"),
            _ => type.ToString(),
        };

        // The Occult Crescent has three kinds of finds; Eureka only has its coffers.
        var find = type switch
        {
            FieldOpType.OccultTreasure or FieldOpType.OccultNorthHornTreasure => T("treasure", "trésor", "Schatz", "財宝"),
            FieldOpType.OccultPot or FieldOpType.OccultNorthHornPot => T("pot", "pot", "Topf", "壺"),
            FieldOpType.OccultGoldenCoffer or FieldOpType.OccultNorthHornGoldenCoffer => T("golden coffer", "coffre doré", "goldene Truhe", "黄金の宝箱"),
            _ => string.Empty,
        };

        var tier = coffer switch
        {
            FieldOpCofferType.Bronze => T("Bronze coffer", "coffre en bronze", "Bronzetruhe", "銅の宝箱"),
            FieldOpCofferType.Silver => T("Silver coffer", "coffre en argent", "Silbertruhe", "銀の宝箱"),
            FieldOpCofferType.Gold => T("Gold coffer", "coffre en or", "Goldtruhe", "金の宝箱"),
            _ => coffer.ToString(),
        };

        if (!withPlace)
            return Capitalized(find.Length > 0 ? $"{find} ({tier})" : tier);

        return find.Length > 0 ? $"{place}, {find} ({tier})" : $"{place} ({tier})";
    }

    /// <summary>How an item is obtained, for the sources the supplemental data set lists.</summary>
    public static string Supplement(ItemSupplementSource source) => source switch
    {
        ItemSupplementSource.Desynth => T("Desynthesis", "Recyclage", "Materialverwertung", "アイテム分解"),
        ItemSupplementSource.Reduction => T("Aetherial Reduction", "Éthérolyse", "Raffination", "精選"),
        ItemSupplementSource.Loot => T("Loot", "Butin", "Beutegut", "戦利品"),
        ItemSupplementSource.Gardening => T("Gardening", "Jardinage", "Gartenbau", "栽培"),
        ItemSupplementSource.SkybuilderHandIn => T("Skybuilder hand-in", "Livraison à Azurée", "Lieferung an die Himmelsstadt", "蒼天街への納品"),
        ItemSupplementSource.CardPacks => T("Card pack", "Pochette Triple Triade", "Boosterkarte", "トライアドパック"),
        ItemSupplementSource.Coffer => T("Coffer", "Coffre", "Truhe", "宝箱"),
        ItemSupplementSource.Logogram => T("Logogram", "Éclat Logos", "Logos-Splitter", "ロゴスシャード"),
        ItemSupplementSource.PalaceOfTheDead => Place(1793, "The Palace of the Dead"),
        ItemSupplementSource.HeavenOnHigh => Place(2775, "Heaven-on-High"),
        ItemSupplementSource.EurekaOrthos => Place(2529, "Eureka Orthos"),
        ItemSupplementSource.PilgrimsTraverse => Place(5277, "Pilgrim's Traverse"),
        ItemSupplementSource.Anemos => Place(2414, "Eureka Anemos"),
        ItemSupplementSource.Pagos => Place(2462, "Eureka Pagos"),
        ItemSupplementSource.Pyros => Place(2530, "Eureka Pyros"),
        ItemSupplementSource.Hydatos => Place(2545, "Eureka Hydatos"),
        ItemSupplementSource.Bozja => Place(3534, "Bozjan Southern Front"),
        ItemSupplementSource.Oizys => Place(5406, "Oizys"),
        ItemSupplementSource.Auxesia => Place(5551, "Auxesia"),
        ItemSupplementSource.Unknown => Source(SourceType.Unknown),
        _ => source.ToString(),
    };
}
