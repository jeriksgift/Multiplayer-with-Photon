using Photon.Pun;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

[DefaultExecutionOrder(-10)]
public sealed class GameHudScreen : MonoBehaviour
{
    [SerializeField] private UIDocument document;
    private HealthComponent health;
    private ToysGameUI menu;
    private VisualElement root;
    private Button menuButton;
    private Label blueScore, redScore, timer, healthValue, respawn;
    private VisualElement healthFill;
    private bool subscribed;
    private WeaponSystem weapon;
    private Label ammoValue, ammoStatus;
    private MobileGameControls mobileControls;
    public bool IsPanelOpen { get; set; }
    private bool scoreboardOpen;
    private CursorLockMode previousLock;
    private bool previousVisible;
    private float nextScoreboardRefresh;
    private LobbySettingsScreen settings;

    private void Start()
    {
        var view = GetComponent<PhotonView>();
        bool local = view && (view.IsMine || (!PhotonNetwork.InRoom && view.ViewID == 0));
        if (!local) { document.gameObject.SetActive(false); enabled = false; return; }
        document.gameObject.SetActive(true);
        root = document.rootVisualElement;
        root.Query<VisualElement>().ForEach(element => element.pickingMode = PickingMode.Ignore);
        root.pickingMode = PickingMode.Ignore;
        menuButton = root.Q<Button>("MenuButton");
        menuButton.pickingMode = PickingMode.Position;
        menu = GetComponent<ToysGameUI>();
        menuButton.clicked += OpenMenu;
        root.Q("MatchSettingsHost").Query<VisualElement>().ForEach(element => element.pickingMode = PickingMode.Position);
        root.Q("MatchSettingsHost").pickingMode = PickingMode.Ignore;
        settings = document.GetComponent<LobbySettingsScreen>();
        if (!settings) settings = document.gameObject.AddComponent<LobbySettingsScreen>();
        GetComponent<InputManager>().Hud = this;
        mobileControls = new MobileGameControls(root, GetComponent<InputManager>());
        root.Q("ScoreArea").pickingMode = PickingMode.Position;
        root.Q("ScoreArea").RegisterCallback<PointerDownEvent>(OpenScoreboard);
        root.Q("ScoreboardOverlay").pickingMode = PickingMode.Position;
        root.Q<ScrollView>("ScoreboardRows").Query<VisualElement>().ForEach(element => element.pickingMode = PickingMode.Position);
        root.Q<Button>("CloseScoreboard").pickingMode = PickingMode.Position;
        root.Q<Button>("CloseScoreboard").clicked += CloseScoreboard;
        blueScore = root.Q<Label>("BlueScore");
        redScore = root.Q<Label>("RedScore");
        timer = root.Q<Label>("MatchTimer");
        healthValue = root.Q<Label>("HealthValue");
        healthFill = root.Q("HealthFill");
        respawn = root.Q<Label>("RespawnStatus");
        ammoValue = root.Q<Label>("AmmoValue");
        ammoStatus = root.Q<Label>("AmmoStatus");
        weapon = GetComponent<WeaponSystem>();
        var ammoArea = root.Q("AmmoArea");
        ammoArea.pickingMode = PickingMode.Position;
        ammoArea.RegisterCallback<PointerDownEvent>(Reload);
        if (weapon) weapon.AmmoChanged += SetAmmo;
        SetAmmo();
        root.Q<Label>("RoomName").enableRichText = false;
        root.Q<Label>("RoomName").text = PhotonNetwork.CurrentRoom != null ? PhotonNetwork.CurrentRoom.Name : "Practice";
        root.Q<Label>("LocalTeam").text = RoomManager.GetLocalTeam() == DataTypes.Team.Blue ? "BLUE TEAM / DEATHMATCH" : "RED TEAM / DEATHMATCH";
        root.Q<Label>("ScoreTarget").text = GameManager.WIN_SCORE.ToString();
        health = GetComponent<HealthComponent>();
        if (health) health.HealthChanged += SetHealth;
        GameManager.OnScoreChanged += SetScores;
        GameManager.OnTimerChanged += SetTimer;
        GameManager.OnMatchEnded += EndMatch;
        subscribed = true;
        SetHealth(1f);
        var game = GameManager.Instance;
        SetScores(game ? game.blueKills : 0, game ? game.redKills : 0);
        SetTimer(game ? game.remainingTime : 0f);
        if (game && game.matchEnded) document.gameObject.SetActive(false);
    }

    private void OpenMenu() { if (settings) settings.Open(); }
    public bool ClosePanel()
    {
        if (scoreboardOpen) { CloseScoreboard(); return true; }
        if (settings && settings.IsOpen) { settings.Close(); return true; }
        return false;
    }
    private void Reload(PointerDownEvent evt) { if (weapon) weapon.Reload(); evt.StopPropagation(); }
    private void Update()
    {
        mobileControls?.Tick();
        if (scoreboardOpen && Time.unscaledTime >= nextScoreboardRefresh) { RefreshScoreboard(); nextScoreboardRefresh = Time.unscaledTime + .25f; }
    }
    private void OpenScoreboard(PointerDownEvent evt)
    {
        evt.StopPropagation();
        if (IsPanelOpen || (menu && menu.IsExitOpen)) return;
        previousLock = Cursor.lockState; previousVisible = Cursor.visible;
        scoreboardOpen = IsPanelOpen = true;
        mobileControls.Reset();
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        root.Q("ScoreboardOverlay").RemoveFromClassList("hud-hidden");
        RefreshScoreboard();
    }
    public void CloseScoreboard()
    {
        if (!scoreboardOpen) return;
        scoreboardOpen = IsPanelOpen = false;
        root.Q("ScoreboardOverlay").AddToClassList("hud-hidden");
        Cursor.lockState = previousLock; Cursor.visible = previousVisible;
    }
    private void RefreshScoreboard()
    {
        var rows = root.Q<ScrollView>("ScoreboardRows"); rows.Clear();
        var game = GameManager.Instance;
        foreach (var team in new[] { DataTypes.Team.Blue, DataTypes.Team.Red })
        {
            var heading = new Label(team.ToString().ToUpperInvariant() + " TEAM"); heading.AddToClassList("scoreboard-heading"); heading.AddToClassList(team == DataTypes.Team.Blue ? "scoreboard-blue" : "scoreboard-red"); rows.Add(heading);
            var columns = new VisualElement(); columns.AddToClassList("scoreboard-row"); columns.AddToClassList("scoreboard-columns");
            var playerColumn = new Label("PLAYER"); playerColumn.AddToClassList("scoreboard-name"); columns.Add(playerColumn);
            foreach (string title in new[] { "KILLS", "DAMAGE" }) { var label = new Label(title); label.AddToClassList("scoreboard-stat"); columns.Add(label); }
            rows.Add(columns);
            foreach (var player in PhotonNetwork.PlayerList.OrderByDescending(p => game && game.playerKills.TryGetValue(p.ActorNumber, out int k) ? k : 0).ThenBy(p => p.ActorNumber))
            {
                if (RoomManager.GetTeam(player) != team) continue;
                int kills = 0; float damage = 0;
                if (game) { game.playerKills.TryGetValue(player.ActorNumber, out kills); game.playerDamage.TryGetValue(player.ActorNumber, out damage); }
                var row = new VisualElement(); row.AddToClassList("scoreboard-row");
                row.EnableInClassList("scoreboard-local", player.IsLocal);
                var name = new Label(player.NickName + (player.IsLocal ? " (YOU)" : "")) { enableRichText = false }; name.AddToClassList("scoreboard-name");
                row.Add(name);
                foreach (string value in new[] { kills.ToString(), Mathf.RoundToInt(damage).ToString() }) { var label = new Label(value); label.AddToClassList("scoreboard-stat"); row.Add(label); }
                rows.Add(row);
            }
        }
    }
    private void OnApplicationFocus(bool focused) { if (!focused) mobileControls?.Reset(); }
    private void OnApplicationPause(bool paused) { if (paused) mobileControls?.Reset(); }
    private void OnDisable() { mobileControls?.Reset(); }
    private void SetAmmo()
    {
        if (!weapon) return;
        ammoValue.text = weapon.AmmoInMagazine.ToString("00") + " / " + WeaponSystem.MagazineSize.ToString("00");
        ammoStatus.text = string.Empty;
        root.Q("ReloadIcon").EnableInClassList("reload-active", weapon.IsReloading);
        ammoValue.EnableInClassList("ammo-empty", weapon.AmmoInMagazine == 0);
    }
    private void SetScores(int blue, int red) { blueScore.text = blue.ToString(); redScore.text = red.ToString(); }
    private void SetTimer(float seconds)
    {
        int value = Mathf.Max(0, Mathf.FloorToInt(seconds));
        timer.text = (value / 60).ToString("00") + ":" + (value % 60).ToString("00");
    }
    private void SetHealth(float value)
    {
        value = Mathf.Clamp01(value);
        healthValue.text = Mathf.RoundToInt(value * 100f).ToString();
        healthFill.style.width = Length.Percent(value * 100f);
        respawn.EnableInClassList("hud-hidden", value > 0f);
    }
    private void EndMatch(int winner, string stats) { document.gameObject.SetActive(false); }
    private void OnDestroy()
    {
        mobileControls?.Dispose();
        root?.Q("AmmoArea")?.UnregisterCallback<PointerDownEvent>(Reload);
        if (!subscribed) return;
        if (health) health.HealthChanged -= SetHealth;
        if (weapon) weapon.AmmoChanged -= SetAmmo;
        GameManager.OnScoreChanged -= SetScores;
        GameManager.OnTimerChanged -= SetTimer;
        GameManager.OnMatchEnded -= EndMatch;
        if (menuButton != null) menuButton.clicked -= OpenMenu;
    }
}
