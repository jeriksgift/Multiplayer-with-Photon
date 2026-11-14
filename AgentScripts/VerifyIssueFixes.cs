using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Photon.Pun;
using Photon.Realtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Hashtable = ExitGames.Client.Photon.Hashtable;

public static class VerifyIssueFixes
{
    sealed class ListedRoom : RoomInfo
    {
        public ListedRoom(string title, int count, bool open = true, bool removed = false) : base(title,
            new Hashtable { { GamePropertyKey.MaxPlayers, 8 }, { GamePropertyKey.PlayerCount, count }, { GamePropertyKey.IsOpen, open }, { GamePropertyKey.IsVisible, true } }) { RemovedFromList = removed; }
    }
    public static string Rooms()
    {
        var holder = new GameObject("Room browser verification"); holder.SetActive(false);
        var manager = holder.AddComponent<LobbyManager>();
        manager.OnRoomListUpdate(new System.Collections.Generic.List<RoomInfo> { new ListedRoom("Arena", 2), new ListedRoom("Full", 8), new ListedRoom("Started", 2, false) });
        Check(manager.AvailableRooms.Count() == 1 && manager.AvailableRooms.Single().Name == "Arena", "Browser included full or closed rooms");
        manager.OnRoomListUpdate(new System.Collections.Generic.List<RoomInfo> { new ListedRoom("Second", 3) });
        Check(manager.AvailableRooms.Count() == 2, "Incremental update dropped another room");
        manager.OnRoomListUpdate(new System.Collections.Generic.List<RoomInfo> { new ListedRoom("Arena", 0, true, true) });
        Check(manager.AvailableRooms.Single().Name == "Second", "Removed room remained in browser");
        UnityEngine.Object.DestroyImmediate(holder);
        var invite = new RoomInvite { kind = "toys-room-invite-v1", room = "Arena", region = "in", version = "test", expires = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds() };
        var copy = Newtonsoft.Json.JsonConvert.DeserializeObject<RoomInvite>(Newtonsoft.Json.JsonConvert.SerializeObject(invite));
        Check(copy.room == invite.room && copy.region == invite.region && copy.expires == invite.expires && copy.version == invite.version, "Invite payload lost fields");
        return "PASS: room cache handles incremental additions/removals, filters full/closed rooms; invitation payload round-trips with room, region, version and expiry.";
    }
    public static async Task<string> BrowserPreview()
    {
        var player = UnityEngine.Object.FindObjectsByType<GameHudScreen>().First();
        player.transform.Find("GameHudDocument").gameObject.SetActive(false);
        var host = new GameObject("Browser preview document");
        var document = host.AddComponent<UIDocument>();
        document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI Toolkit/MyUIToolkits/LobbyRuntimePanelSettings.asset");
        document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI Toolkit/MyUIToolkits/lobby.uxml");
        var root = document.rootVisualElement;
        var holder = new GameObject("Inactive browser controller"); holder.SetActive(false);
        var manager = holder.AddComponent<LobbyManager>();
        manager.OnRoomListUpdate(new System.Collections.Generic.List<RoomInfo> { new ListedRoom("Warehouse", 2), new ListedRoom("Friday arena", 5) });
        var screen = holder.AddComponent<LobbyScreen>();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        foreach (var pair in new System.Collections.Generic.Dictionary<string, object> { { "root", root }, { "roomList", root.Q<ScrollView>("AvailableRooms") }, { "roomSearch", root.Q<TextField>("RoomSearch") }, { "invitationList", root.Q("RoomInvitations") }, { "lobbyManager", manager } }) typeof(LobbyScreen).GetField(pair.Key, flags).SetValue(screen, pair.Value);
        typeof(LobbyScreen).GetMethod("RefreshRooms", flags).Invoke(screen, null);
        Check(root.Q<ScrollView>("AvailableRooms").childCount == 2, "Room browser did not render rooms");
        root.Q<TextField>("RoomSearch").value = "WARE";
        typeof(LobbyScreen).GetMethod("RefreshRooms", flags).Invoke(screen, null);
        Check(root.Q<ScrollView>("AvailableRooms").childCount == 1 && root.Q<ScrollView>("AvailableRooms").Q<Label>().text == "Warehouse", "Case insensitive room search failed");
        root.Q<TextField>("RoomSearch").value = "";
        typeof(LobbyScreen).GetMethod("RefreshRooms", flags).Invoke(screen, null);
        await Task.Delay(200);
        return "PASS: room rows render; case insensitive name search works. Preview ready.";
    }
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    public static string Restore()
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Login.unity");
        return "Restored Login scene in Edit mode.";
    }
    public static string DisconnectedTimer()
    {
        Check(!PhotonNetwork.InRoom, "Timer check requires no active room");
        var host = new GameObject("Disconnected timer check"); host.SetActive(false);
        try
        {
            var game = host.AddComponent<GameManager>();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(GameManager).GetField("timerRunning", flags).SetValue(game, true);
            var loop = (System.Collections.IEnumerator)typeof(GameManager).GetMethod("MasterTimerLoop", flags).Invoke(game, null);
            Check(loop.MoveNext() && !loop.MoveNext(), "Disconnected host continued timer writes");
            return "PASS: timer stops after its pending wait if disconnected, without accessing a missing room.";
        }
        finally { UnityEngine.Object.DestroyImmediate(host); }
    }
    public static async Task<string> Preview()
    {
        SceneManager.LoadScene("Game"); await Task.Delay(500);
        return "HUD preview ready";
    }
    public static string Scoreboard()
    {
        var player = UnityEngine.Object.FindObjectsByType<PlayerUI>().Single(p => p.photonView.IsMine);
        var root = player.transform.Find("GameHudDocument").GetComponent<UIDocument>().rootVisualElement;
        using (var evt = PointerDownEvent.GetPooled()) { var score = root.Q("ScoreArea"); evt.target = score; score.SendEvent(evt); }
        return "Scoreboard opened";
    }
    public static string Imports()
    {
        AssetDatabase.Refresh();
        foreach (string file in new[] { "lobby", "team-selection", "game-hud" })
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI Toolkit/MyUIToolkits/" + file + ".uxml");
            Check(tree != null && tree.Instantiate().childCount > 0, "Cannot import " + file);
        }
        foreach (string prefab in new[] { "PlayerWithGFX", "PlayerWithGFX_Red" })
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/" + prefab + ".prefab");
            Check(Mathf.Approximately(new SerializedObject(player.GetComponent<PlayerMovement>()).FindProperty("runSpeed").floatValue, 6.4f), "Sprint speed incorrect: " + prefab);
        }
        return "PASS: all modified UXML imports; Blue and Red use 6.4 sprint speed.";
    }
    public static async Task<string> Setup()
    {
        Check(Application.isPlaying, "Requires Play mode");
        PhotonNetwork.OfflineMode = true;
        PhotonNetwork.CreateRoom("Issue fixes test");
        PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { RoomManager.KeyTeam, 0 }, { RoomManager.KeyTeamIndex, 0 } });
        SceneManager.LoadScene("Game");
        await Task.Delay(700);
        return "Offline match ready at frame " + Time.frameCount;
    }
    public static async Task<string> Runtime()
    {
        var game = GameManager.Instance;
        game.playerDamage[9] = 60;
        game.playerKills[9] = 3; game.blueKills = 3;
        game.OnRoomPropertiesUpdate(new Hashtable { { "livePlayerStats", "9:1:20" }, { "blueKills", 1 } });
        Check(game.playerDamage[9] == 60 && game.playerKills[9] == 3 && game.blueKills == 3, "Old network echo rolled back host stats");
        var player = UnityEngine.Object.FindObjectsByType<PlayerUI>().Single(p => p.photonView.IsMine);
        var hudRoot = player.GetComponentInChildren<GameHudScreen>().GetComponent<GameHudScreen>();
        var document = player.transform.Find("GameHudDocument").GetComponent<UIDocument>();
        var root = document.rootVisualElement;
        var slider = root.Q<SliderInt>("HudLookSensitivity");
        Check(slider != null && slider.lowValue == 0 && slider.highValue == 100, "Integer sensitivity missing");
        var controls = root.Q("MobileControls");
        var input = player.GetComponent<InputManager>();
        var mobile = (MobileGameControls)typeof(GameHudScreen).GetField("mobileControls", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hudRoot);
        input.TouchMove = Vector2.up; mobile.Tick();
        Check(!input.TouchSprint, "Forward joystick still auto-sprints");
        var sprint = root.Q("Sprint");
        using (var down = PointerDownEvent.GetPooled()) { down.target = sprint; sprint.SendEvent(down); }
        mobile.Tick(); Check(input.TouchSprint, "Sprint tap did not enable sprint");
        using (var up = PointerUpEvent.GetPooled()) { up.target = sprint; sprint.SendEvent(up); }
        mobile.Tick(); Check(input.TouchSprint && sprint.ClassListContains("sprint-active"), "Sprint toggle did not persist or highlight");
        mobile.Reset(); Check(!input.TouchSprint && !sprint.ClassListContains("sprint-active"), "Reset stuck sprint");
        int frame = Time.frameCount; await Task.Delay(150); Check(Time.frameCount > frame, "Player loop frozen");
        return "PASS: stale host echo cannot roll back damage/kills; 0-100 integer sensitivity; joystick walks; sprint tap toggles and highlights; reset clears sprint; player loop advances.";
    }
}
