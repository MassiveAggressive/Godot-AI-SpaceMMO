using System.Linq;
using Godot;
using SpaceMMO.Client.Combat;
using SpaceMMO.Client.Dev;
using SpaceMMO.Client.Economy;
using SpaceMMO.Client.Net;
using SpaceMMO.Client.Settings;
using SpaceMMO.Client.Social;
using SpaceMMO.Client.Space;
using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Industry;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.Protocol;
using SpaceMMO.Shared.World;

namespace SpaceMMO.Client.UI;

/// <summary>
/// In-game HUD: the <see cref="QuickBar"/> at the bottom (keys 1-9, 0 and, on the second bar, F1-F10); invitations; the death notice, reward
/// pop-ups and short notices (the server's too). J opens the <see cref="WarpMenu"/>
/// (a digit takes a planet, J again or Esc closes it; Esc also calls off a warp being made ready: <see cref="WarpBar"/>). There is no target panel (the locked target shows only in space, with its ring and bars).
/// <para>
/// Everything else is a <see cref="HudWindow"/>, opened from the <see cref="WindowBar"/> along the left edge or
/// with its key: hangar (H), equipment (E), inventory (R), assets (A), shop (B), chat (Enter), social (O), map (M), ship (G), pilot (I), pet (L) and settings
/// (F12), P launches or calls back the pet (keys can be changed in the settings, <see cref="KeyBindings"/>); the
/// ship's hull and shield and the pilot's name, level and credits are in the small "Gemi" and "Pilot" windows. The
/// last two buttons of the bar open the warp menu and log out. The bar's buttons do what the window keys do, and the quick bar's slots what
/// 1-0 do. Esc has no
/// button for the target (touch screens will need one).
/// </para>
/// The root ignores the mouse, so clicks outside the panels reach the space view.
/// </summary>
[GlobalClass]
public partial class Hud : Control
{
    private const float NoticeShowSeconds = 3f;

    [Signal] public delegate void LogoutRequestedEventHandler();

    [Export] public PlayerCombat Combat { get; set; } = null!;
    [Export] public EntityManager Entities { get; set; } = null!;
    [Export] public PlayerHangar Hangar { get; set; } = null!;

    [Export] public Label DeathLabel { get; set; } = null!;
    /// <summary>What was just gained, one line each at the top.</summary>
    [Export] public GainFeed Gains { get; set; } = null!;
    [Export] public Label NoticeLabel { get; set; } = null!;

    [Export] public QuickBar QuickBar { get; set; } = null!;
    [Export] public PlayerSocial Social { get; set; } = null!;
    [Export] public InvitePanel Invites { get; set; } = null!;

    [Export] public WindowBar Bar { get; set; } = null!;
    /// <summary>Holds every window; shown only in game.</summary>
    [Export] public Control Windows { get; set; } = null!;
    [Export] public HangarWindow HangarWindow { get; set; } = null!;
    [Export] public EquipmentWindow EquipmentWindow { get; set; } = null!;
    [Export] public InventoryWindow InventoryWindow { get; set; } = null!;
    /// <summary>What the hangar, equipment and inventory windows share: the ship being edited and the commands.</summary>
    private HangarDesk _desk = null!;
    [Export] public ShopWindow ShopWindow { get; set; } = null!;
    [Export] public ChatPanel Chat { get; set; } = null!;
    [Export] public SocialWindow SocialWindow { get; set; } = null!;
    [Export] public MapWindow MapWindow { get; set; } = null!;
    [Export] public StarSystemWindow StarSystemWindow { get; set; } = null!;
    [Export] public PetWindow PetWindow { get; set; } = null!;

    /// <summary>The player's pet commands, shared by the pet window and the quick bar.</summary>
    private PetControl _pet = null!;
    [Export] public ShipStatsWindow ShipStatsWindow { get; set; } = null!;
    [Export] public PlayerStatsWindow PlayerStatsWindow { get; set; } = null!;
    [Export] public SettingsWindow SettingsWindow { get; set; } = null!;
    [Export] public AssetsWindow AssetsWindow { get; set; } = null!;
    [Export] public BoostWindow BoostWindow { get; set; } = null!;
    [Export] public LogBookWindow LogBookWindow { get; set; } = null!;
    [Export] public QuestWindow QuestWindow { get; set; } = null!;
    [Export] public SkillWindow SkillWindow { get; set; } = null!;
    [Export] public IndustryWindow IndustryWindow { get; set; } = null!;

    private float _noticeTimeLeft;
    /// <summary>Frames per second in the bottom right corner, when the settings ask for it.</summary>
    private Label _fps = null!;
    /// <summary>Shown while the ship is in the radiation zone (past the map's edges), where it takes damage.</summary>
    private Label _radiation = null!;
    private double _untilFps;
    private PlayerWarp _warp = null!;
    private WarpMenu _warpMenu = null!;
    private Button _warpButton = null!;
    /// <summary>Debug builds with <c>--open-warp[=map]</c> open the warp menu once in game, with that map's side panels (screenshot tests).</summary>
    private bool _openWarp;
    /// <summary>Debug builds with <c>--open-hangar[=n]</c> open the hangar (0), the equipment (1; 3 and 4 on the drones and pet tabs, 5 with the named fittings, 6 trying out) or both (2) once in game (screenshot tests).</summary>
    private int _openHangarTab = -1;
    /// <summary>Debug builds with <c>--open-shop[=tab]</c> open the shop once in game (screenshot tests).</summary>
    private int _openShopTab = -1;
    /// <summary>Debug builds with <c>--open-stats</c> open the ship and pilot windows once in game (screenshot tests).</summary>
    private bool _openStats;
    /// <summary>Debug builds with <c>--open-social[=tab]</c> open the social window once in game (screenshot tests).</summary>
    private int _openSocialTab = -1;
    /// <summary>Debug builds with <c>--open-settings</c> open the settings window once in game (screenshot tests).</summary>
    private bool _openSettings;
    /// <summary>Debug builds with <c>--open-quickbar</c> open the quick bar's palette once in game (screenshot tests).</summary>
    private bool _openQuickBar;
    private int _openQuickBarTab;
    /// <summary>Debug builds with <c>--open-materials</c> open the inventory and the boosts once in game.</summary>
    private bool _openMaterials;
    /// <summary>Debug builds with <c>--open-assets</c> open the assets window once in game.</summary>
    private bool _openAssets;
    /// <summary>Debug builds with <c>--open-stars</c> open the star system window once in game.</summary>
    private bool _openStars;
    /// <summary>Debug builds with <c>--open-pet</c> open the pet window once in game.</summary>
    private bool _openPet;
    /// <summary>Debug builds with <c>--open-progress[=skills]</c> open the quest (or skill) window once in game.</summary>
    private bool _openProgress;
    private bool _openSkills;
    /// <summary>Debug builds with <c>--open-industry[=tab]</c> open the production window once in game.</summary>
    private int _openIndustryTab = -1;

    public override void _Ready()
    {
        NetworkClient.Instance.Noticed += ShowNotice;
        Combat.Rewarded += OnRewarded;
        Combat.Hinted += ShowNotice;
        Hangar.Refused += OnHangarRefused;
        Hangar.AmmoRanOut += OnAmmoRanOut;
        Theme = UiStyle.CreateTheme();
        var selling = new SellPrompt { Name = "SellPrompt" };
        AddChild(selling);
        selling.Setup(Hangar);
        _desk = new HangarDesk(Hangar, IsDocked, IsAtOutpost, IsPetNear) { Selling = selling };
        Hangar.StationHere = () => IsAtStation() ? NetworkClient.Instance.CurrentMap!.Id : 0;
        HangarWindow.Setup(Hangar, _desk);
        EquipmentWindow.Setup(_desk);
        InventoryWindow.Setup(_desk);
        InventoryWindow.View.WindowRequested += OpenInventory;
        AssetsWindow.Setup(Hangar);
        AssetsWindow.MapRequested += StarSystemWindow.Show;
        HangarWindow.AssetsRequested += AssetsWindow.Open;
        HangarWindow.EditRequested += ship => EditShip(ship);
        HangarWindow.Selected += ship =>
        {
            if (EquipmentWindow.IsOpen) _desk.Edit(ship);
        };
        // Opened on its own the equipment is that of the ship flown.
        EquipmentWindow.OpenChanged += open =>
        {
            if (!open) _desk.Edit(null);
        };
        ShopWindow.Setup(Hangar);
        MapWindow.Minimap.Setup(Entities, Combat);
        Chat.Setup(Social);
        SocialWindow.Setup(Social, Chat);
        _pet = new PetControl(Hangar, Entities);
        PetWindow.Setup(Hangar, _pet);
        _pet.Launched += PetWindow.Open;
        PetWindow.EquipmentRequested += () => EditShip(null, EquipmentWindow.PetTab);
        PetWindow.ShopRequested += () => ShopWindow.OpenTab(ShopWindow.PetTab);
        QuickBar.Setup(Hangar, Combat, _pet, ShowNotice);
        StarSystemWindow.Setup(Hangar);
        StarSystemWindow.WarpRequested += map => _warp.To(map);
        ShopWindow.QuickBuyAdded += QuickBar.AddPurchase;
        ShopWindow.QuickBuyRemoved += QuickBar.RemovePurchase;
        ShopWindow.HasQuickBuy = QuickBar.HasPurchase;
        ShipStatsWindow.Setup(Entities, Hangar);
        PlayerStatsWindow.Setup(Combat, Hangar);
        BoostWindow.Setup(Hangar);
        QuestWindow.Setup(Hangar, IsAtStation);
        SkillWindow.Setup(Hangar);
        IndustryWindow.Setup(Hangar, IsDocked);
        Hangar.ShipLost += OnShipLost;
        Hangar.QuestCompleted += quest =>
        {
            ShowNotice($"Görev tamamlandı: {quest.Title}. Ödülünü Görevler penceresinden ({KeyBindings.Label(KeyAction.Quests)}) al.");
            LogBookWindow.Add($"Görev tamamlandı: {quest.Title}", UiStyle.Good);
            QuestWindow.CallAttention();
        };
        Hangar.JobFinished += job =>
        {
            var text = $"{(job.IsBuild ? "Üretim" : job.Kind == JobKind.Copy ? "Kopyalama" : "Araştırma")} bitti: {IndustryBuildPanel.Text(job)}";
            ShowNotice($"{text}. {MapCatalog.Get(job.Station).Name} istasyonunda Üretim penceresinden ({KeyBindings.Label(KeyAction.Industry)}) teslim al.");
            LogBookWindow.Add(text, UiStyle.Good);
            IndustryWindow.CallAttention();
        };
        Hangar.JobCollected += job => Gain($"Teslim alındı: {IndustryBuildPanel.Text(job)}", UiStyle.Good);
        Hangar.BlueprintFound += plan => Gain($"Bulundu: {IndustryBuildPanel.CopyText(plan.Product, plan.RunsLeft ?? 0)}", UiStyle.Accent);
        Hangar.SkillRaised += OnSkillRaised;
        Hangar.MasteryRaised += (type, level) => Gain($"{ItemCatalog.Get(type).Name} ustalığı {level}. seviyeye çıktı (hasar +%{(Mastery.FactorAt(level) - 1f) * 100:0})", UiStyle.Good);
        Hangar.MaterialsGained += OnMaterialsGained;
        Hangar.EnergyGained += OnEnergyGained;
        Entities.NpcDestroyed += name => LogBookWindow.Add($"{name} yok edildi", UiStyle.Text);
        Invites.Setup(Social);
        Bar.Setup(HangarWindow, EquipmentWindow, InventoryWindow, AssetsWindow, ShopWindow, BoostWindow, Chat, SocialWindow, MapWindow, StarSystemWindow, PetWindow, ShipStatsWindow, PlayerStatsWindow,
            LogBookWindow, QuestWindow, SkillWindow, IndustryWindow, SettingsWindow);
        _warp = new PlayerWarp(Entities, Combat);
        var warpBar = new WarpBar
        {
            Name = "WarpBar", AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 1f, AnchorBottom = 1f, OffsetBottom = -150f, OffsetTop = -150f,
            GrowHorizontal = GrowDirection.Both, GrowVertical = GrowDirection.Begin,
        };
        warpBar.Setup(_warp);
        AddChild(warpBar);
        _warpMenu = new WarpMenu { Name = "WarpMenu" };
        _warpMenu.Setup(_warp);
        AddChild(_warpMenu);
        _warpButton = Bar.AddAction("Warp", "", () => _warpMenu.OpenAt(_warpButton.GetGlobalRect().Position + new Vector2(WindowBar.ButtonSize + 3, 0)));
        Bar.AddAction("Logout", "Çıkış Yap", OnLogoutPressed);
        DeathLabel.Visible = false;
        NoticeLabel.Visible = false;
        _fps = new Label
        {
            AnchorLeft = 1, AnchorTop = 1, AnchorRight = 1, AnchorBottom = 1,
            OffsetLeft = -90, OffsetTop = -24, OffsetRight = -8, OffsetBottom = -4,
            GrowHorizontal = GrowDirection.Begin, GrowVertical = GrowDirection.Begin,
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _fps.AddThemeFontSizeOverride("font_size", 12);
        _fps.AddThemeColorOverride("font_color", UiStyle.TextDim);
        AddChild(_fps);
        _radiation = new Label
        {
            Text = "Radyasyon bölgesindesin: gemin hasar alıyor!",
            AnchorLeft = 0.5f, AnchorRight = 0.5f, OffsetTop = 150, GrowHorizontal = GrowDirection.Both,
            HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore, Visible = false,
        };
        _radiation.AddThemeFontSizeOverride("font_size", 20);
        _radiation.AddThemeColorOverride("font_color", new Color(1f, 0.45f, 0.35f));
        _radiation.AddThemeColorOverride("font_outline_color", Colors.Black);
        _radiation.AddThemeConstantOverride("outline_size", 4);
        AddChild(_radiation);
        ShowShortcuts();
        KeyBindings.Changed += ShowShortcuts;

        if (OS.IsDebugBuild() && (CommandLine.Has("open-hangar") || CommandLine.Value("open-hangar") is not null))
            _openHangarTab = int.TryParse(CommandLine.Value("open-hangar"), out var tab) ? tab : 0;
        if (OS.IsDebugBuild() && (CommandLine.Has("open-shop") || CommandLine.Value("open-shop") is not null))
            _openShopTab = int.TryParse(CommandLine.Value("open-shop"), out var shopTab) ? shopTab : 0;
        _openStats = OS.IsDebugBuild() && CommandLine.Has("open-stats");
        if (OS.IsDebugBuild() && (CommandLine.Has("open-social") || CommandLine.Value("open-social") is not null))
            _openSocialTab = int.TryParse(CommandLine.Value("open-social"), out var socialTab) ? socialTab : 0;
        _openSettings = OS.IsDebugBuild() && CommandLine.Has("open-settings");
        _openQuickBar = OS.IsDebugBuild() && (CommandLine.Has("open-quickbar") || CommandLine.Value("open-quickbar") is not null);
        _openQuickBarTab = int.TryParse(CommandLine.Value("open-quickbar"), out var quickTab) ? quickTab : 0;
        _openMaterials = OS.IsDebugBuild() && CommandLine.Has("open-materials");
        _openAssets = OS.IsDebugBuild() && CommandLine.Has("open-assets");
        _openStars = OS.IsDebugBuild() && CommandLine.Has("open-stars");
        _openWarp = OS.IsDebugBuild() && (CommandLine.Has("open-warp") || CommandLine.Value("open-warp") is not null);
        _openPet = OS.IsDebugBuild() && CommandLine.Has("open-pet");
        _openProgress = OS.IsDebugBuild() && (CommandLine.Has("open-progress") || CommandLine.Value("open-progress") is not null);
        _openSkills = CommandLine.Value("open-progress") == "skills";
        if (OS.IsDebugBuild() && (CommandLine.Has("open-industry") || CommandLine.Value("open-industry") is not null))
            _openIndustryTab = int.TryParse(CommandLine.Value("open-industry"), out var industryTab) ? industryTab : 0;
    }

    public override void _ExitTree()
    {
        KeyBindings.Changed -= ShowShortcuts;
        Combat.Rewarded -= OnRewarded;
        Combat.Hinted -= ShowNotice;
        Hangar.Refused -= OnHangarRefused;
        Hangar.AmmoRanOut -= OnAmmoRanOut;
        Hangar.ShipLost -= OnShipLost;
        Hangar.MaterialsGained -= OnMaterialsGained;
        Hangar.EnergyGained -= OnEnergyGained;
        NetworkClient.Instance.Noticed -= ShowNotice;
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || @event is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.Escape && _warpMenu.IsOpen) _warpMenu.Close();
        else if (key.Keycode == Key.Escape && _warp.Cancel()) ShowNotice("Warp iptal edildi.");
        else if (_warpMenu.IsOpen && key.Keycode is >= Key.Key1 and <= Key.Key9) _warpMenu.ChoosePlanet((int)(key.Keycode - Key.Key0)); // not the quick bar's now
        else if (key.Keycode != Key.Escape)
        {
            HandleKey(key.Keycode);
            return;
        }
        else return; // the space view's: it drops the target
        GetViewport().SetInputAsHandled();
    }

    private void HandleKey(Key key)
    {
        if (KeyBindings.ActionFor(key) is not { } action) return;
        switch (action)
        {
            case KeyAction.Hangar:
                HangarWindow.Toggle();
                break;
            case KeyAction.Equipment:
                EquipmentWindow.Toggle();
                break;
            case KeyAction.Inventory:
                InventoryWindow.Toggle();
                break;
            case KeyAction.Shop:
                ShopWindow.Toggle();
                break;
            case KeyAction.Jump:
                if (_warpMenu.IsOpen) _warpMenu.Close();
                else _warpMenu.OpenAt(GetLocalMousePosition());
                break;
            case KeyAction.Social:
                SocialWindow.Toggle();
                break;
            case KeyAction.Map:
                MapWindow.Toggle();
                break;
            case KeyAction.StarSystem:
                StarSystemWindow.Toggle();
                break;
            case KeyAction.PetWindow:
                PetWindow.Toggle();
                break;
            case KeyAction.PetLaunch:
                LaunchPet();
                break;
            case KeyAction.ShipStats:
                ShipStatsWindow.Toggle();
                break;
            case KeyAction.Assets:
                AssetsWindow.Toggle();
                break;
            case KeyAction.Boosts:
                BoostWindow.Toggle();
                break;
            case KeyAction.PilotStats:
                PlayerStatsWindow.Toggle();
                break;
            case KeyAction.LogBook:
                LogBookWindow.Toggle();
                break;
            case KeyAction.Quests:
                QuestWindow.Toggle();
                break;
            case KeyAction.Skills:
                SkillWindow.Toggle();
                break;
            case KeyAction.Industry:
                IndustryWindow.Toggle();
                break;
            case KeyAction.Settings:
                SettingsWindow.Toggle();
                break;
            default:
                if (KeyBindings.SlotOf(action) is not (>= 0 and var slot)) return; // F11 is the main scene's
                QuickBar.Activate(slot);
                break;
        }
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Shows a ship's equipment (null: the ship flown); the inventory is in the same window.</summary>
    private void EditShip(ShipId? ship, int tab = EquipmentWindow.ShipTab)
    {
        _desk.EndTrial();
        _desk.Edit(ship);
        EquipmentWindow.ShowTab(tab);
        EquipmentWindow.Open();
    }

    /// <summary>Another inventory window, on a place; it is gone when closed.</summary>
    private void OpenInventory(Place place)
    {
        var window = GD.Load<PackedScene>(InventoryWindow.SceneFilePath).Instantiate<InventoryWindow>();
        window.Name = "InventoryWindowExtra";
        Windows.AddChild(window);
        window.Setup(_desk);
        window.View.WindowRequested += OpenInventory;
        window.OpenChanged += open =>
        {
            if (!open) window.QueueFree();
        };
        window.Position = InventoryWindow.Position + new Vector2(36, 36);
        window.Open(place);
    }

    /// <summary>The first time after the update that gave things a place: where everything was put.</summary>
    private void ShowMoveNotice(HangarState state)
    {
        if (state.Notice is null)
        {
            _moveNotice?.QueueFree(); // read, or another pilot is in now
            _moveNotice = null;
        }
        if (state.Notice is not { } notice || _moveNotice is not null) return;
        var emptied = notice.Ships.Where(ship => state.Owns(ship.Ship))
            .Select(ship => $"\n· {state.ShipName(ship.Ship)}: {ship.Things} parça").ToList();
        _moveNotice = new AcceptDialog
        {
            Title = notice.OnlyIndustry ? "Üretimin artık bir yeri var" : "Eşyaların artık bir yeri var", OkButtonText = "Anladım", DialogAutowrap = true, MinSize = new Vector2I(460, 0),
            DialogText = notice.OnlyIndustry
                ? $"Parçaların, planların ve üretim işlerin artık bir üste duruyor: hepsi {MapCatalog.Get(notice.Station).Name} istasyonunda. Üretim, bulunduğun üssün parçalarını ve planlarını kullanır; ikisi de geminin deposunda taşınır. "
                  + "Kaydettiğin gemi dizilimi, Ekipman penceresindeki Dizilimler sekmesinde adlı dizilimlere dönüştü."
                : $"Bir eşya, durduğu istasyonda ya da geminde kullanılır; gemi yalnızca kendi deposundaki cephaneyi atar ve istasyona gelince oradakinden kendiliğinden tamamlanır. Uçtuğun gemide olmayan her şeyin {MapCatalog.Get(notice.Station).Name} istasyonunda. "
                + $"Neyin nerede olduğunu Varlıklar penceresi ({KeyBindings.Label(KeyAction.Assets)}) gösterir."
                + (emptied.Count == 0 ? "" : $"\n\nAynı eşya artık birden çok gemiye takılamıyor. Şu gemilerdeki ortak eşyalar başka bir gemide kaldı:{string.Concat(emptied)}"),
        };
        _moveNotice.VisibilityChanged += () =>
        {
            if (!_moveNotice.Visible) Hangar.Send(HangarActionType.DismissMoveNotice, 0);
        };
        AddChild(_moveNotice);
        _moveNotice.PopupCentered();
    }

    private AcceptDialog? _moveNotice;

    /// <summary>Launches the pet or calls it back (the pet window's power button does the same).</summary>
    private void LaunchPet()
    {
        if (_pet.Pet is not { } pet)
        {
            ShowNotice(_pet.WhyNone);
            return;
        }
        _pet.Launch(!pet.Out);
        ShowNotice(pet.Out ? "Pet uzaya çıkıyor." : "Pet geri çağrıldı.");
    }

    /// <summary>Writes the player's keys into the windows' tooltips (and the window bar's).</summary>
    private void ShowShortcuts()
    {
        HangarWindow.ShortcutText = KeyBindings.Label(KeyAction.Hangar);
        EquipmentWindow.ShortcutText = KeyBindings.Label(KeyAction.Equipment);
        InventoryWindow.ShortcutText = KeyBindings.Label(KeyAction.Inventory);
        ShopWindow.ShortcutText = KeyBindings.Label(KeyAction.Shop);
        AssetsWindow.ShortcutText = KeyBindings.Label(KeyAction.Assets);
        BoostWindow.ShortcutText = KeyBindings.Label(KeyAction.Boosts);
        SocialWindow.ShortcutText = KeyBindings.Label(KeyAction.Social);
        MapWindow.ShortcutText = KeyBindings.Label(KeyAction.Map);
        StarSystemWindow.ShortcutText = KeyBindings.Label(KeyAction.StarSystem);
        PetWindow.ShortcutText = KeyBindings.Label(KeyAction.PetWindow);
        ShipStatsWindow.ShortcutText = KeyBindings.Label(KeyAction.ShipStats);
        PlayerStatsWindow.ShortcutText = KeyBindings.Label(KeyAction.PilotStats);
        LogBookWindow.ShortcutText = KeyBindings.Label(KeyAction.LogBook);
        QuestWindow.ShortcutText = KeyBindings.Label(KeyAction.Quests);
        SkillWindow.ShortcutText = KeyBindings.Label(KeyAction.Skills);
        IndustryWindow.ShortcutText = KeyBindings.Label(KeyAction.Industry);
        SettingsWindow.ShortcutText = KeyBindings.Label(KeyAction.Settings);
        _warpButton.TooltipText = $"Warp ({KeyBindings.Label(KeyAction.Jump)})";
    }

    public override void _Process(double delta)
    {
        var inGame = NetworkClient.Instance.CurrentState == NetworkClient.State.InGame;
        UpdateDeath(inGame);
        UpdateWindows(inGame);
        _radiation.Visible = inGame && !Combat.IsDead && Entities.PlayerShip is { } me && NetworkClient.Instance.CurrentMap?.Contains(me.GamePosition) == false;
        _fps.Visible = ClientSettings.ShowFps;
        if (_fps.Visible && (_untilFps -= delta) <= 0)
        {
            _untilFps = 0.5;
            _fps.Text = $"{Engine.GetFramesPerSecond():0} FPS";
        }

        if (_noticeTimeLeft > 0f)
        {
            _noticeTimeLeft -= (float)delta;
            NoticeLabel.Visible = _noticeTimeLeft > 0f;
        }
    }

    /// <summary>The ship is gone: the death note and the log book tell what the insurance paid for it.</summary>
    private void OnShipLost(ShipLoss loss)
    {
        var paid = UiKit.Money(loss.InsuredCredits, Currency.Credits);
        _insured = $"\nSigorta gemi için {paid} ödedi. Kalanların bir kısmı enkazda.";
        LogBookWindow.Add($"{ShipCatalog.Get(loss.Type).Name} kaybedildi, sigorta {paid} ödedi", UiStyle.Bad);
    }

    private void UpdateDeath(bool inGame)
    {
        DeathLabel.Visible = inGame && Combat.IsDead;
        if (!DeathLabel.Visible)
        {
            _insured = "";
            return;
        }
        var seconds = Mathf.Max(0.0, (Combat.RespawnAtLocalMs - NetworkClient.LocalNowMs) / 1000.0);
        var here = NetworkClient.Instance.CurrentMap;
        var faction = NetworkClient.Instance.Welcome?.Faction;
        var where = here is null || faction is not { } own || MapCatalog.RespawnMapFor(own, here.Id) == here.Id
            ? ""
            : $"{MapCatalog.Get(MapCatalog.RespawnMapFor(own, here.Id)).Name} üssünde ";
        DeathLabel.Text = $"Gemin yok edildi\nÜstündeki her şeyle birlikte kaybettin{_insured}\n{Mathf.CeilToInt(seconds)} sn içinde {where}yeniden doğacaksın";
    }

    /// <summary>The window bar and the windows show only in game; debug flags open some once the ship is there.</summary>
    private void UpdateWindows(bool inGame)
    {
        QuickBar.Visible = inGame && Hangar.State is not null;
        Bar.Visible = inGame;
        Windows.Visible = inGame;
        if (!inGame || Entities.PlayerShip is null || Hangar.State is null) return;
        ShowMoveNotice(Hangar.State);
        if (_openSocialTab >= 0)
        {
            SocialWindow.OpenTab(_openSocialTab);
            _openSocialTab = -1;
        }
        if (_openHangarTab >= 0)
        {
            if (_openHangarTab > 0)
                EditShip(null, _openHangarTab switch { 3 => EquipmentWindow.DronesTab, 4 => EquipmentWindow.PetTab, _ => EquipmentWindow.ShipTab });
            if (_openHangarTab == 5) EquipmentWindow.ShowFittings();
            if (_openHangarTab == 6) _desk.Try(FittingTrial.Of(Hangar.State, Hangar.State.ActiveShip));
            if (_openHangarTab is 0 or 2) HangarWindow.Open();
            if (CommandLine.Has("maximize")) HangarWindow.ToggleMaximized();
            _openHangarTab = -1;
        }
        if (_openShopTab >= 0)
        {
            ShopWindow.OpenTab(_openShopTab);
            if (CommandLine.Has("maximize")) ShopWindow.ToggleMaximized();
            _openShopTab = -1;
        }
        if (_openStats)
        {
            ShipStatsWindow.Open();
            PlayerStatsWindow.Open();
            _openStats = false;
        }
        if (_openQuickBar)
        {
            if (!QuickBar.PaletteOpen) QuickBar.TogglePalette();
            QuickBar.ShowCategoryAt(_openQuickBarTab);
            _openQuickBar = false;
        }
        if (_openSettings)
        {
            SettingsWindow.Open();
            _openSettings = false;
        }
        if (_openMaterials)
        {
            InventoryWindow.Open();
            BoostWindow.Open();
            _openMaterials = false;
        }
        if (_openAssets)
        {
            AssetsWindow.Open();
            _openAssets = false;
        }
        if (_openStars)
        {
            StarSystemWindow.Open();
            _openStars = false;
        }
        if (_openProgress)
        {
            if (_openSkills) SkillWindow.Open();
            else QuestWindow.Open();
            _openProgress = false;
        }
        if (_openIndustryTab >= 0)
        {
            IndustryWindow.OpenTab(_openIndustryTab);
            _openIndustryTab = -1;
        }
        if (_openWarp)
        {
            _warpMenu.OpenAt(Size * new Vector2(0.3f, 0.3f));
            if (int.TryParse(CommandLine.Value("open-warp"), out var id) && MapCatalog.Find(id) is { } shown)
                _warpMenu.Show(shown.Planet ?? id, shown.IsMoon ? id : 0);
            _openWarp = false;
        }
        if (_openPet)
        {
            PetWindow.Open();
            _openPet = false;
        }
    }

    /// <summary>
    /// At a station whose hangar takes changes (the server checks it too): not at the outpost on 5-4, which has no
    /// hangar.
    /// </summary>
    private bool IsDocked() =>
        IsInGame() && Entities.PlayerShip is { } me && NetworkClient.Instance.CurrentMap?.IsAtHangar(me.GamePosition) == true;

    /// <summary>At any station (the outpost's too), where quests are taken.</summary>
    private bool IsAtStation() =>
        IsInGame() && Entities.PlayerShip is { } me && NetworkClient.Instance.CurrentMap?.IsAtStation(me.GamePosition) == true;

    /// <summary>
    /// Whether materials can pass between the ship and the pet: a pet put away is aboard; one out in space has to be
    /// close enough (the server checks it too).
    /// </summary>
    private bool IsPetNear() =>
        IsInGame() && Entities.PlayerShip is { } me && (_pet.Ship is not { } pet
            || System.Numerics.Vector2.Distance(pet.GamePosition, me.GamePosition) <= PetCatalog.TransferRange);

    /// <summary>At the outpost's station (5-4), where pirate materials are turned into energy.</summary>
    private bool IsAtOutpost() =>
        IsInGame() && Entities.PlayerShip is { } me && NetworkClient.Instance.CurrentMap?.IsAtOutpost(me.GamePosition) == true;

    private bool IsInGame() =>
        NetworkClient.Instance.CurrentState == NetworkClient.State.InGame && !Combat.IsDead && Hangar.State is not null;

    private void OnHangarRefused(string message)
    {
        if (ShopWindow.Visible || _desk.Speaker?.IsVisibleInTree() == true) return; // the window that asked shows it itself
        ShowNotice(message);
    }

    private void OnAmmoRanOut(AmmoType type, AmmoType? next) =>
        ShowNotice(next is { } other
            ? $"{AmmoCatalog.Get(type).Name} cephane bitti, {AmmoCatalog.Get(other).Name} cephaneye geçildi."
            : "Lazer cephanen bitti. Mağazanın Cephane bölümünden alabilirsin.");

    private string _insured = "";

    private void ShowNotice(string text)
    {
        NoticeLabel.Text = text;
        NoticeLabel.Visible = true;
        _noticeTimeLeft = NoticeShowSeconds;
    }

    /// <summary>A skill rose: a line among the gains, and what it opened as a notice.</summary>
    private void OnSkillRaised(SkillType skill, int level)
    {
        Gain($"{SkillCatalog.Get(skill).Name} yeteneği {level}. seviyeye çıktı", UiStyle.Good);
        var opened = Requirements.Unlocks(skill, level);
        if (opened.Count == 0) return;
        var text = $"Yeni açıldı: {string.Join(", ", opened)}";
        ShowNotice(text);
        LogBookWindow.Add(text, UiStyle.Good);
    }

    private void OnMaterialsGained(MaterialType type, int count) =>
        Gain($"+{count} {MaterialCatalog.Get(type).Name}", UiStyle.MaterialColor(type));

    private void OnEnergyGained(long energy) => Gain($"+{energy:N0} Enerji", UiStyle.EnergyColor);

    private void OnRewarded(RewardPacket reward)
    {
        if (reward.Xp > 0) Gain($"+{reward.Xp:N0} XP", UiStyle.Heading);
        if (reward.Credits > 0) Gain($"+{reward.Credits:N0} kredi", UiStyle.Amber);
        if (reward.Eter > 0) Gain($"+{reward.Eter:N0} Eter", new Color(0.75f, 0.6f, 1f));
    }

    /// <summary>A gain line on top of the screen, kept in the log book too.</summary>
    private void Gain(string text, Color color)
    {
        Gains.Add(text, color);
        LogBookWindow.Add(text, color);
    }

    private void OnLogoutPressed() => EmitSignal(SignalName.LogoutRequested);
}
