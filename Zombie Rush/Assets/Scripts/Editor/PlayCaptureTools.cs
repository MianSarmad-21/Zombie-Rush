using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ZombieRush.Player;

namespace ZombieRush.EditorTools
{
    /// Zombie Rush > Player > Capture Third Person (Play): enters Play mode, switches the player to
    /// third person and saves screenshots to Docs/Look/Play_*.png: over the shoulder looking level,
    /// up and down, plus close side and front shots of the body holding each gun. Then leaves Play
    /// mode. Started from outside with the Temp/ZR_RunPlayCapture marker (report: Temp/ZR_PlayCapture.log).
    [InitializeOnLoad]
    static class PlayCaptureTools
    {
        const string Key = "ZR_PlayCaptureActive";
        const string ModeKey = "ZR_PlayCaptureMode";
        const string Folder = "Docs/Look";
        static bool running;
        static double startTime;
        static int step;
        static bool planPaused;   // the plan opened the pause menu itself: don't undo it as a focus-loss pause
        static readonly StringBuilder log = new StringBuilder();

        static PlayCaptureTools()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(Key, false) && EditorApplication.isPlaying) Begin();
        }

        [MenuItem("Zombie Rush/Player/Capture Third Person (Play)")]
        public static void Run() => Run("");

        /// mode "" = standing shots per gun; "firemove" = moving with and without firing.
        public static void Run(string mode)
        {
            SessionState.SetString(ModeKey, mode ?? "");
            SessionState.SetBool(Key, true);
            if (EditorApplication.isPlaying) Begin();
            else EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (!SessionState.GetBool(Key, false)) return;
            if (s == PlayModeStateChange.EnteredPlayMode) Begin();
            else if (s == PlayModeStateChange.EnteredEditMode) SessionState.EraseBool(Key);
        }

        static void Begin()
        {
            if (running) return;
            running = true;
            step = 0;
            nextTime = 0;
            haveStart = false;
            relayTask = null; relayLog.Clear();
            Application.runInBackground = true; // the game pauses itself when the editor loses focus
            plan = null;
            log.Clear();
            startTime = EditorApplication.timeSinceStartup;
            planPaused = false;
            EditorApplication.update += Tick;
        }

        static void Finish(string line)
        {
            log.AppendLine(line);
            EditorApplication.update -= Tick;
            running = false;
            File.WriteAllText("Temp/ZR_PlayCapture.log", log.ToString());
            SessionState.EraseBool(Key);
            EditorApplication.ExitPlaymode();
        }

        static List<(float wait, System.Action act)> plan;
        static double nextTime;
        static double extraWait;   // an action can ask for more time before the next one
        static System.Threading.Tasks.Task<string> relayTask;
        static readonly StringBuilder relayLog = new StringBuilder();

        // Runs the plan one action at a time; each action waits its own time (real seconds) after it.
        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            double t = EditorApplication.timeSinceStartup - startTime;
            if (t < 3.0 || t < nextTime) return;

            try
            {
                var switcher = PlayerViewSwitcher.Local;
                if (switcher == null && SessionState.GetString(ModeKey, "") == "retry" && step > 0 && t < 200) { nextTime = t + 0.5; return; }   // the level is reloading
                if (switcher == null) { Finish("FAILED: no PlayerViewSwitcher in play."); return; }
                if (!planPaused) ZombieRush.Core.GameManager.Instance?.Resume(); // undo a focus-loss pause
                if (step == 0 && !ZombieRush.Net.NetSession.IsRunning && SessionState.GetString(ModeKey, "") == "uishots")
                {
                    // the lobby first, as the player sees it, before any match starts
                    Directory.CreateDirectory(Folder);
                    ScreenCapture.CaptureScreenshot($"{Folder}/UI_Lobby.png");
                    SessionState.SetString(ModeKey, "uishots2");
                    nextTime = t + 1.5; return;
                }
                if (step == 0 && !ZombieRush.Net.NetSession.IsRunning && SessionState.GetString(ModeKey, "").StartsWith("diffmenu"))
                {
                    // the lobby's CHOOSE DIFFICULTY screen as the player sees it (Docs/Look/UI_Difficulty.png), then a match
                    string dm = SessionState.GetString(ModeKey, "");
                    var lob = Object.FindAnyObjectByType<ZombieRush.Net.NetLobbyUI>();
                    if (dm == "diffmenu") { if (t < 10) { nextTime = t + 1; return; } if (lob != null && lob.view.startButton != null) lob.view.startButton.onClick.Invoke(); SessionState.SetString(ModeKey, "diffmenu2"); nextTime = t + 1.5; return; }
                    if (dm == "diffmenu2") { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/UI_Difficulty.png"); log.AppendLine($"  difficulty now {ZombieRush.Core.GameMode.Level}"); SessionState.SetString(ModeKey, "diffmenu3"); nextTime = t + 1.0; return; }
                }
                if (step == 0 && !ZombieRush.Net.NetSession.IsRunning)
                {
                    // tests start a match themselves: "net..." modes host directly (a built client can join), the rest play solo
                    string m = SessionState.GetString(ModeKey, "");
                    if (m == "netrelay" && relayTask != null) { step = 1; nextTime = t + 1.0; return; }   // already asked
                    if (m == "netrelay")
                    {
                        // a real online squad through Unity Relay: the plan reports the code or the error
                        ZombieRush.Net.NetSession.Status += s => relayLog.AppendLine("  status: " + s);
                        relayTask = ZombieRush.Net.NetSession.HostSquadAsync();
                        ZombieRush.Effects.IntroCutscene.Enabled = m == "intro" || m == "introsquad" || m == "introstart";   // the helicopter intro only in its own tests
                        ZombieRush.Effects.IntroCutscene.PreviewSquad = m == "introsquad";   // the squad seating, without a network
                        ZombieRush.Core.GameManager.Instance?.BeginMatch();
                        var lob = Object.FindAnyObjectByType<ZombieRush.Net.NetLobbyUI>();
                        if (lob != null) lob.gameObject.SetActive(false);
                        nextTime = t + 1.0; return;
                    }
                    bool ok = m.StartsWith("net") ? ZombieRush.Net.NetSession.StartDirectHost() : ZombieRush.Net.NetSession.StartSolo();
                    if (!ok) { Finish("FAILED: could not start the match."); return; }
                    ZombieRush.Effects.IntroCutscene.Enabled = m == "intro" || m == "introsquad" || m == "introstart";   // the helicopter intro only in its own tests
                    ZombieRush.Effects.IntroCutscene.PreviewSquad = m == "introsquad";   // the squad seating, without a network
                    ZombieRush.Core.GameManager.Instance?.BeginMatch();
                    var lobby = Object.FindAnyObjectByType<ZombieRush.Net.NetLobbyUI>();
                    if (lobby != null) lobby.gameObject.SetActive(false);
                    nextTime = t + 1.0; return;
                }
                if (plan == null || step == 0) plan = BuildPlan(switcher, SessionState.GetString(ModeKey, ""));
                if (step >= plan.Count) { plan = null; Finish($"Done: {log}"); return; }
                plan[step].act();
                nextTime = t + plan[step].wait + extraWait;
                extraWait = 0;
                step++;
            }
            catch (System.Exception e) { plan = null; Finish("FAILED: " + e); }
        }

        static Vector3 startSpawn; static float startSpawnYaw;

        static List<(float, System.Action)> BuildPlan(PlayerViewSwitcher switcher, string mode)
        {
            var player = switcher.GetComponent<PlayerController>();
            var weapons = switcher.GetComponent<PlayerWeaponController>();
            var cam = switcher.playerCamera;
            var p = new List<(float, System.Action)>
            {
                (0.7f, () => { startSpawn = switcher.transform.position; startSpawnYaw = switcher.transform.eulerAngles.y; MoveToOpenSpot(switcher.transform); }),
                (0.7f, () => switcher.SetView(CharacterView.ThirdPerson)),
                (0.3f, () => SetPitch(player, 0f)),
            };

            if (mode == "retry")
            {
                // user: "when I click retry after dying the zombies don't respawn". Fight a little, die, press the
                // game over RESTART button (GameManager.RestartLevel), then watch the reloaded level: does the solo
                // match start again, does the wave loop run, do zombies come?
                p.Clear();
                System.Action<string> probe = tag =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>();
                    var gm2 = ZombieRush.Core.GameManager.Instance;
                    var nm = Unity.Netcode.NetworkManager.Singleton;
                    log.AppendLine($"  {tag} t={Time.time:0.0}: running {ZombieRush.Net.NetSession.IsRunning} server {ZombieRush.Net.NetSession.IsServer} mode {ZombieRush.Net.NetSession.Mode} " +
                        $"nm {(nm == null ? "none" : $"{nm.GetEntityId()} listening {nm.IsListening} shutting {nm.ShutdownInProgress}")} state {(gm2 != null ? gm2.State.ToString() : "-")} " +
                        $"match {(ZombieRush.Net.MatchNet.Instance != null)} battle {(ZombieRush.World.SafeBase.Instance != null && ZombieRush.World.SafeBase.Instance.BattleStarted)} " +
                        $"wave {(wm != null ? wm.CurrentWave : -1)} alive {(wm != null ? wm.AliveCount : -1)} zombies {Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>().Length} " +
                        $"player {(PlayerViewSwitcher.Local != null ? PlayerViewSwitcher.Local.transform.position.ToString("F0") : "none")}");
                };
                System.Action stepOut = () => { var s = PlayerViewSwitcher.Local; if (s != null) MoveToOpenSpot(s.transform, true); };
                p.Add((1.0f, () => probe("start")));
                p.Add((1.0f, stepOut));
                for (int k = 0; k < 6; k++) p.Add((2.5f, () => probe("before death")));
                p.Add((2.0f, () => { var gm2 = ZombieRush.Core.GameManager.Instance; gm2.autoRestartDelay = 0f; var ph = PlayerViewSwitcher.Local.GetComponent<PlayerHealth>(); ph.TakeDamage(99999f); }));
                p.Add((0.5f, () => probe("dead")));
                p.Add((0.0f, () => { log.AppendLine("  -- RESTART pressed"); ZombieRush.Core.GameManager.Instance.RestartLevel(); }));
                for (int k = 0; k < 4; k++) p.Add((2.0f, () => probe("after reload, in base")));
                p.Add((1.0f, stepOut));
                for (int k = 0; k < 8; k++) p.Add((2.5f, () => probe("after reload, stepped out")));
                return p;
            }

            if (mode == "perf")
            {
                // 40 Wanderers from 6 to 60 m: frame time and triangles with distance detail on, then
                // with every zombie forced to full detail.
                var crowd = new List<GameObject>();
                p.Add((0.5f, () =>
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie_Wanderer.prefab");
                    for (int i = 0; i < 40; i++)
                    {
                        float dist = Mathf.Lerp(6f, 60f, i / 39f);
                        float ang = i * 47f;
                        Vector3 pos = switcher.transform.position + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * dist;
                        if (Physics.Raycast(pos + Vector3.up * 30f, Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
                        var z = Object.Instantiate(prefab, pos, Quaternion.LookRotation(switcher.transform.position - pos));
                        var rise = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>();
                        if (rise != null) rise.enabled = false;
                        var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>();
                        if (ai != null) ai.enabled = false;
                        z.GetComponent<ZombieRush.Zombie.ZombieHealth>().Anim.SetSpeed(0.5f);
                        crowd.Add(z);
                    }
                    log.AppendLine($"  Spawned {crowd.Count} Wanderers, 6-60 m away.");
                }));
                p.Add((2.0f, () => StartPerf()));
                p.Add((3.0f, () => StopPerf("Distance detail ON ")));
                p.Add((0.1f, () => { foreach (var z in crowd) { var g = z.GetComponentInChildren<LODGroup>(); if (g != null) g.ForceLOD(0); } }));
                p.Add((1.0f, () => StartPerf()));
                p.Add((3.0f, () => StopPerf("Full detail forced")));
                p.Add((0.1f, () => { foreach (var z in crowd) Object.Destroy(z); }));
                return p;
            }

            if (mode == "fpp")
            {
                // First person: is each gun visible, and where is it?
                void State(string name)
                {
                    foreach (var w in weapons.weapons)
                    {
                        var vm = w.GetComponent<ZombieRush.Weapons.WeaponViewModel>();
                        var rs = w.GetComponentsInChildren<Renderer>(true);
                        int on = rs.Count(r => r.enabled && r.gameObject.activeInHierarchy);
                        Vector3 lp = vm != null && vm.model != null ? vm.model.localPosition : Vector3.zero;
                        Vector3 vp = cam.WorldToViewportPoint(w.transform.position);
                        log.AppendLine($"  {name} {w.name}: active {w.gameObject.activeInHierarchy}, renderers on {on}/{rs.Length}, model local {lp}, on screen at {vp}");
                    }
                    log.AppendLine($"  {name} camera local {cam.transform.localPosition}, view {(switcher.IsThirdPerson ? "TPP" : "FPP")}, near clip {cam.nearClipPlane}");
                }
                p.Add((1.0f, () => switcher.SetView(CharacterView.FirstPerson)));
                p.Add((0.2f, () => { Shot(cam, "FPP_Start"); State("start"); }));
                for (int i = weapons.weapons.Length - 1; i >= 0; i--)
                {
                    int idx = i;
                    p.Add((1.0f, () => { weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); }));
                    p.Add((0.2f, () => { Shot(cam, "FPP_" + weapons.weapons[idx].name); State(weapons.weapons[idx].name); }));
                }
                return p;
            }

            if (mode == "weapons")
            {
                // Each gun: hold, firing burst, a reload in six frames, then switching to the next gun.
                // No zombies, so nothing interrupts.
                p.Add((0.1f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph0 = switcher.GetComponent<PlayerHealth>(); if (ph0 != null) ph0.enabled = false;
                }));
                int n = weapons.weapons.Length;
                for (int i = 0; i < n; i++)
                {
                    int idx = i;
                    string g = weapons.weapons[idx].name;
                    p.Add((0.9f, () => { weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); weapons.RefillAmmo(); }));
                    p.Add((0.2f, () => { Side(switcher.transform, $"Gun_{g}_Hold", 70f); var ar = switcher.GetComponentInChildren<WeaponAimRig>(); if (ar != null) log.AppendLine($"  {g} hold: {ar.Describe()}"); }));
                    p.Add((0.05f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire)));
                    for (int k = 0; k < 3; k++) { int f = k; p.Add((0.08f, () => Side(switcher.transform, $"Gun_{g}_Fire{f}", 70f))); }
                    p.Add((0.3f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire)));
                    p.Add((0.05f, () => { var w = weapons.CurrentWeapon; w.TryReload(); log.AppendLine($"  {g}: reload {(w.IsReloading ? "started" : "NOT started")}, {w.data.reloadTime:0.0} s."); }));
                    float rt = Mathf.Max(0.6f, weapons.weapons[idx].data.reloadTime);
                    for (int k = 0; k < 6; k++)
                    {
                        int f = k;
                        p.Add((rt / 6f - 0.05f, () => { Side(switcher.transform, $"Gun_{g}_Reload{f}", 70f); log.AppendLine($"  {g} reload frame {f}: progress {weapons.CurrentWeapon.ReloadProgress:0.00}"); }));
                    }
                    p.Add((0.4f, () => { }));
                }
                // Switching: frames while the old gun goes down and the new one comes up.
                p.Add((0.1f, () => weapons.SelectWeapon(0)));
                for (int k = 0; k < 5; k++) { int f = k; p.Add((0.09f, () => Side(switcher.transform, $"Gun_Swap{f}", 70f))); }
                // First person: reload and draw as the player sees it.
                p.Add((0.6f, () => switcher.SetView(CharacterView.FirstPerson)));
                p.Add((0.05f, () => { weapons.SelectWeapon(n - 1); }));
                p.Add((0.15f, () => Shot(cam, "Gun_FPP_Draw")));
                p.Add((0.6f, () => { weapons.CurrentWeapon.TryUse(); }));
                p.Add((0.1f, () => weapons.CurrentWeapon.TryReload()));
                for (int k = 0; k < 4; k++) { int f = k; p.Add((0.45f, () => Shot(cam, $"Gun_FPP_Reload{f}"))); }
                return p;
            }

            if (mode == "safelabel")
            {
                // The floating SAFE ZONE sign: Game view shots looking at it from inside the base,
                // from just outside, and from far out in the city (world-space canvases do show in
                // camera renders, but the Game view also proves its size on the real screen).
                var sbase = ZombieRush.World.SafeBase.Instance;
                var pc = switcher.GetComponent<PlayerController>();
                var pcc = switcher.GetComponent<CharacterController>();
                var terrain = Terrain.activeTerrain;
                var pitchField = typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (sbase == null) { p.Add((0.1f, () => log.AppendLine("  FAILED: no safe base."))); return p; }
                var spots = new[] { ("Inside", sbase.radius - 4f, 200f), ("Edge", sbase.radius + 12f, 200f), ("Far", 90f, 120f), ("VeryFar", 200f, 300f) };
                foreach (var (tag, dist, ang) in spots)
                {
                    p.Add((0.6f, () =>
                    {
                        Vector3 dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                        Vector3 v = sbase.Center + dir * dist;
                        v.y = (terrain != null ? terrain.SampleHeight(v) + terrain.transform.position.y : v.y) + 0.05f;
                        if (pcc != null) pcc.enabled = false;
                        switcher.transform.position = v;
                        if (pcc != null) pcc.enabled = true;
                        var label = ZombieRush.UI.SafeZoneLabel.Instance;
                        Vector3 target = label != null ? label.transform.position : sbase.Center + Vector3.up * 20f;
                        Vector3 flat = target - v; flat.y = 0f;
                        switcher.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
                        // Tilt the view up toward the sign (pitch is negative when looking up).
                        float up = Mathf.Atan2(target.y - (v.y + 1.7f), flat.magnitude) * Mathf.Rad2Deg;
                        if (pitchField != null && pc != null) { pitchField.SetValue(pc, -Mathf.Clamp(up * 0.8f, 0f, 60f)); pc.ResetPitchLimits(); }
                    }));
                    p.Add((0.5f, () =>
                    {
                        Directory.CreateDirectory(Folder);
                        ScreenCapture.CaptureScreenshot($"{Folder}/Play_SafeLabel_{tag}.png");
                        var label = ZombieRush.UI.SafeZoneLabel.Instance;
                        var g = label != null ? label.GetComponent<CanvasGroup>() : null;
                        float d = label != null ? Vector3.Distance(label.transform.position, cam.transform.position) : -1f;
                        log.AppendLine($"  {tag}: {dist:0} m from base centre; label {(label != null ? $"at {label.transform.position}, {d:0} m from camera, scale {label.transform.localScale.x:0.000} ({label.canvasHeight * label.transform.localScale.x:0.0} m tall), alpha {(g != null ? g.alpha : -1f):0.00}" : "MISSING")}");
                    }));
                }
                return p;
            }

            if (mode == "basefire")
            {
                // Can a player inside the safe base shoot zombies waiting outside it? In 8 directions:
                // a zombie just outside the edge, the player 3 m inside; log what the shot meets first
                // (same ray and mask as WeaponBase.HitScan), then fire the real gun and check the damage.
                var sbase = ZombieRush.World.SafeBase.Instance;
                var pwc = switcher.GetComponent<PlayerWeaponController>();
                if (sbase == null || pwc == null) { p.Add((0.1f, () => log.AppendLine("  FAILED: no safe base or no weapons."))); return p; }
                var pcc = switcher.GetComponent<CharacterController>();
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie_Wanderer.prefab");
                var terrain = Terrain.activeTerrain;
                float Ground(Vector3 v) => terrain != null ? terrain.SampleHeight(v) + terrain.transform.position.y : v.y;
                void Put(Vector3 v)
                {
                    v.y = Ground(v) + 0.05f;
                    if (pcc != null) pcc.enabled = false;
                    switcher.transform.position = v;
                    if (pcc != null) pcc.enabled = true;
                }
                int blocked = 0, hits = 0;
                p.Add((0.5f, () => log.AppendLine($"  base centre {sbase.Center}, radius {sbase.radius:0.0}, view {(switcher.IsThirdPerson ? "third" : "first")} person, gun {pwc.CurrentWeapon?.name}")));
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * 45f;
                    ZombieRush.Zombie.ZombieHealth z = null;
                    p.Add((0.4f, () =>
                    {
                        Vector3 dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                        Vector3 zpos = sbase.Center + dir * (sbase.radius + 1.8f);
                        zpos.y = Ground(zpos);
                        var go = Object.Instantiate(pf, zpos, Quaternion.LookRotation(-dir, Vector3.up));
                        var rz = go.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                        var ai = go.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.enabled = false;
                        z = go.GetComponent<ZombieRush.Zombie.ZombieHealth>();
                        Put(sbase.Center + dir * Mathf.Max(1f, sbase.radius - 3f));
                        switcher.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                    }));
                    p.Add((0.3f, () =>
                    {
                        var weapon = pwc.CurrentWeapon;
                        var cam2 = pwc.playerCamera != null ? pwc.playerCamera : cam;
                        Vector3 chest = z.transform.position + Vector3.up * 1.3f;
                        Vector3 aim = (chest - cam2.transform.position).normalized;
                        Vector3 origin = cam2.transform.position;
                        var vs = switcher;
                        origin = vs.AimOrigin(origin, aim);
                        aim = (chest - origin).normalized;
                        string first = "nothing";
                        bool clear = false;
                        if (Physics.Raycast(origin, aim, out var hit, 200f, weapon.hitMask, QueryTriggerInteraction.Ignore))
                        {
                            clear = hit.collider.GetComponentInParent<ZombieRush.Zombie.ZombieHealth>() == z;
                            first = $"{hit.collider.name} ({hit.collider.GetType().Name}, layer {LayerMask.LayerToName(hit.collider.gameObject.layer)}, parent {(hit.collider.transform.parent != null ? hit.collider.transform.parent.name : "-")}) at {hit.distance:0.0} m";
                        }
                        if (!clear) blocked++;
                        if (ang == 0f || ang == 180f) { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Play_BaseFire_{ang:000}.png"); }
                        float before = z.CurrentHealth;
                        cam2.transform.rotation = Quaternion.LookRotation(chest - cam2.transform.position, Vector3.up);
                        bool fired = weapon.TryUse();
                        float after = z.CurrentHealth;
                        if (after < before) hits++;
                        log.AppendLine($"  dir {ang:000}: player in base {(sbase.Contains(switcher.transform.position) ? "yes" : "NO")}, first hit {first} -> {(clear ? "ZOMBIE" : "BLOCKED")}; real shot fired {fired}, zombie hp {before:0} -> {after:0}");
                        Object.Destroy(z.gameObject);
                    }));
                }
                p.Add((0.2f, () => log.AppendLine($"  summary: {8 - blocked}/8 clear lines, {hits}/8 real shots hurt the zombie")));
                return p;
            }

            if (mode == "zonegrow")
            {
                // The zone opening up on its own: the player stands just inside the edge, wave 5 is announced
                // (warning) and cleared; the wall moves out one step. Wide shots
                // from above, the radius and the player's distance from the centre over time.
                var zm = ZombieRush.World.ZoneManager.Instance;
                var pcc = switcher.GetComponent<CharacterController>();
                if (zm == null) { p.Add((0.1f, () => log.AppendLine("  FAILED: no ZoneManager."))); return p; }
                int every = Mathf.Max(1, zm.Config.wavesPerExpand);
                Vector3 dir = Vector3.forward;
                void Wide(string tag)
                {
                    var go = new GameObject("CaptureCam");
                    try
                    {
                        var cam = go.AddComponent<Camera>();
                        cam.fieldOfView = 60f;
                        Vector3 at = switcher.transform.position;
                        go.transform.position = at - dir * 14f + Vector3.up * 12f;
                        go.transform.LookAt(at + dir * 4f);
                        var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render();
                        RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
                        Directory.CreateDirectory(Folder);
                        File.WriteAllBytes($"{Folder}/Zone_{tag}.png", tex.EncodeToPNG());
                        RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
                    }
                    finally { Object.DestroyImmediate(go); }
                }
                string State() => $"radius {zm.CurrentRadius:0.0} -> {zm.TargetRadius:0.0} (min {zm.minRadius:0}, max {zm.maxRadius:0}), next expansion after wave {zm.NextExpandWave}, " +
                                  $"player {Vector3.Distance(new Vector3(switcher.transform.position.x, 0f, switcher.transform.position.z), new Vector3(zm.center.x, 0f, zm.center.z)):0.0} m from the centre, inside {zm.Shape.Contains(switcher.transform.position)}";
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    dir = zm.Forward != Vector3.zero ? zm.Forward : Vector3.forward;
                    Vector3 at = zm.center + dir * (zm.CurrentRadius - 2f);
                    if (pcc != null) pcc.enabled = false;
                    switcher.transform.SetPositionAndRotation(at + Vector3.up * 1f, Quaternion.LookRotation(-dir, Vector3.up));
                    if (pcc != null) pcc.enabled = true;
                    log.AppendLine($"  start: {State()}");
                }));
                p.Add((0.8f, () => { Wide("Start"); ZombieRush.Core.GameEvents.RaiseWaveAnnounced(every); log.AppendLine($"  wave {every} announced: {State()}"); }));
                p.Add((0.5f, () => { ScreenCapture.CaptureScreenshot($"{Folder}/Zone_Warn.png"); }));
                p.Add((0.3f, () => { ZombieRush.Core.GameEvents.RaiseWaveCompleted(every, 5f); log.AppendLine($"  wave {every} cleared: {State()}"); }));
                for (int k = 0; k < 8; k++)
                {
                    int f = k;
                    p.Add((1.0f, () => { log.AppendLine($"  +{f + 1} s: {State()}"); if (f == 2) { Wide("Moving"); ScreenCapture.CaptureScreenshot($"{Folder}/Zone_Toast.png"); } }));
                }
                p.Add((0.2f, () => { Wide("Done"); log.AppendLine($"  done: {State()}"); }));
                return p;
            }

            if (mode == "chests")
            {
                // Loot chests + zone fog: the fog from inside the zone; chests spawned for wave 1; one opened for real
                // (hold E through the touch path), shots of every stage; the loot picked up.
                var sbase = ZombieRush.World.SafeBase.Instance;
                var zm = ZombieRush.World.ZoneManager.Instance;
                var ph = switcher.GetComponent<PlayerHealth>();
                var inv = switcher.GetComponent<PlayerInventory>();
                var pwc = switcher.GetComponent<PlayerWeaponController>();
                var pcc = switcher.GetComponent<CharacterController>();
                var pc = switcher.GetComponent<PlayerController>();
                var pitchField = typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var spawner = zm != null ? zm.GetComponent<ZombieRush.World.ChestSpawner>() : null;
                if (sbase == null || zm == null || spawner == null) { p.Add((0.1f, () => log.AppendLine("  FAILED: no safe base, zone or ChestSpawner (run chests)."))); return p; }
                void Put(Vector3 at, Vector3 look, float pitchDown)
                {
                    if (pcc != null) pcc.enabled = false;
                    switcher.transform.position = at + Vector3.up * 0.05f;
                    if (pcc != null) pcc.enabled = true;
                    var f = look - at; f.y = 0f;
                    if (f.sqrMagnitude > 0.001f) switcher.transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
                    if (pitchField != null && pc != null) { pitchField.SetValue(pc, pitchDown); pc.ResetPitchLimits(); }
                }
                void Snap(string tag) { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Chest_{tag}.png"); }
                ZombieRush.World.LootChest chest = null;
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var fx = zm.boundaryVisual != null ? zm.boundaryVisual.GetComponent<ZombieRush.World.ZoneBoundaryFX>() : null;
                    log.AppendLine($"  zone radius {zm.CurrentRadius:0}, fog {(fx != null && fx.fogMaterial != null ? fx.fogMaterial.name : "OFF")}; next expansion after wave {zm.NextExpandWave}");
                }));
                // fog: from 8 m inside the zone wall looking out, and from the base door looking out
                Vector3 outDir = (sbase.Center - zm.center).sqrMagnitude > 1f ? (sbase.Center - zm.center).normalized : Vector3.forward;
                outDir = Quaternion.Euler(0f, 60f, 0f) * Vector3.forward;
                p.Add((0.8f, () => Put(zm.center + outDir * (zm.CurrentRadius - 8f), zm.center + outDir * (zm.CurrentRadius + 30f), -4f)));
                p.Add((0.4f, () => Snap("FogEdge")));
                p.Add((0.8f, () => Put(zm.center + outDir * (sbase.radius + 2f), zm.center + outDir * (zm.CurrentRadius + 30f), -6f)));
                p.Add((0.4f, () => Snap("FogFromBase")));
                // chests for wave 1
                p.Add((0.4f, () =>
                {
                    int n = spawner.Spawn(1, 3);
                    log.AppendLine($"  spawned {n} chests: " + string.Join(", ", ZombieRush.World.LootChest.All.Select(c => $"{c.name} at {c.transform.position:F0}")));
                    chest = ZombieRush.World.LootChest.All.FirstOrDefault();
                }));
                p.Add((0.5f, () => { if (chest != null) Put(chest.transform.position + chest.transform.forward * 4.5f + chest.transform.right * 1.5f, chest.transform.position, 18f); }));
                p.Add((0.5f, () => Snap("Closed")));
                p.Add((0.3f, () =>
                {
                    if (chest == null) return;
                    Put(chest.transform.position + chest.transform.forward * 1.7f, chest.transform.position, 30f);
                    ph.TakeDamage(40f);   // out of the safe base: hurt, so a medkit is wanted
                    inv.TakeReserveAmmo(pwc.CurrentWeapon.data, inv.GetReserveAmmo(pwc.CurrentWeapon.data) - 5);
                }));
                p.Add((0.3f, () => { log.AppendLine($"  prompt target {(ZombieRush.World.ChestPrompt.Target == chest ? "THIS chest" : "none")}"); Snap("Prompt"); ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Interact); }));
                p.Add((0.45f, () => { log.AppendLine($"  holding: progress {chest?.Progress:0.00}"); Snap("Shaking"); }));
                // keep holding until the lock breaks, then snap the break, the lid and the loot in flight at set delays
                float brokeAt = -1f; int shots = 0;
                for (int s = 0; s < 40; s++)
                    p.Add((0.07f, () =>
                    {
                        if (chest == null || shots >= 3) return;
                        if (brokeAt < 0f && chest.Opened)
                        {
                            brokeAt = Time.time;
                            ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Interact);
                            log.AppendLine($"  lock broke after the hold");
                        }
                        if (brokeAt < 0f) return;
                        float since = Time.time - brokeAt;
                        if (shots == 0 && since >= 0.05f) { Snap("LockBreak"); shots++; }
                        else if (shots == 1 && since >= 0.45f) { Snap("LidOpening"); shots++; }
                        else if (shots == 2 && since >= 0.75f) { Snap("LootFlying"); shots++; }
                    }));
                p.Add((0.1f, () => { ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Interact); log.AppendLine($"  opened {chest?.Opened}, stage shots {shots}"); }));
                p.Add((0.9f, () =>
                {
                    Put(chest.transform.position + chest.transform.forward * 4f + chest.transform.right * 1.2f, chest.transform.position + chest.transform.forward * 1f, 22f);
                    log.AppendLine("  loot on the ground: " + string.Join(", ", Object.FindObjectsByType<ZombieRush.World.ChestReward>().Select(r => r.kind + " " + r.amount)
                        .Concat(Object.FindObjectsByType<ZombieRush.World.AmmoPickup>().Where(a => a.name.StartsWith("AmmoDrop")).Select(a => "Ammo " + a.weapon.weaponName + " " + a.amount))));
                }));
                p.Add((0.4f, () => Snap("Open")));
                // walk over the loot (health dropped first so a medkit is wanted)
                float hp = 0, ar = 0; int ammo = 0;
                p.Add((0.2f, () =>
                {
                    hp = ph.CurrentHealth; ar = ph.CurrentArmor; ammo = inv.GetReserveAmmo(pwc.CurrentWeapon.data);
                }));
                p.Add((0.1f, () => { }));
                foreach (int k in new[] { 0, 1, 2, 3 })
                {
                    p.Add((0.5f, () =>
                    {
                        var items = Object.FindObjectsByType<ZombieRush.World.ChestReward>().Select(r => r.transform)
                            .Concat(Object.FindObjectsByType<ZombieRush.World.AmmoPickup>().Where(a => a.name.StartsWith("AmmoDrop")).Select(a => a.transform)).ToList();
                        if (items.Count > 0) Put(items[0].position, items[0].position + chest.transform.forward, 30f);
                    }));
                }
                p.Add((0.5f, () => { Snap("Collected"); log.AppendLine($"  after walking over the loot: health {hp:0} -> {ph.CurrentHealth:0}, armour {ar:0} -> {ph.CurrentArmor:0}, reserve {ammo} -> {inv.GetReserveAmmo(pwc.CurrentWeapon.data)}"); }));
                return p;
            }

            if (mode == "baselook")
            {
                // The furnished base: the gun tables from the hall, a table close up, the lanterns outside at night,
                // a lantern flame close up; then real pick-ups: an AK from a table, rifle ammo from a box (reserve
                // lowered first), an armour vest, and a zombie-style ammo drop on the ground.
                var sbase = ZombieRush.World.SafeBase.Instance;
                var pwc = switcher.GetComponent<PlayerWeaponController>();
                var inv = switcher.GetComponent<PlayerInventory>();
                var ph = switcher.GetComponent<PlayerHealth>();
                var pcc = switcher.GetComponent<CharacterController>();
                var pc = switcher.GetComponent<PlayerController>();
                var pitchField = typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var furn = sbase != null ? sbase.transform.Find("BaseFurniture") : null;
                if (furn == null || pwc == null) { p.Add((0.1f, () => log.AppendLine("  FAILED: no BaseFurniture (run basefurnish) or no weapons."))); return p; }
                var tables = furn.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Bench_")).OrderBy(t => t.name).ToArray();
                var lanterns = furn.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Lantern_")).ToArray();
                var rifle = pwc.weapons.First(w => w.name == "Rifle").data;
                void Put(Vector3 at, Vector3 look, float pitchDown)
                {
                    if (pcc != null) pcc.enabled = false;
                    switcher.transform.position = at + Vector3.up * 0.05f;
                    if (pcc != null) pcc.enabled = true;
                    var f = look - at; f.y = 0f;
                    if (f.sqrMagnitude > 0.001f) switcher.transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
                    if (pitchField != null && pc != null) { pitchField.SetValue(pc, pitchDown); pc.ResetPitchLimits(); }
                }
                void Snap(string tag) { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Base_{tag}.png"); }
                Vector3 Front(Transform t, float d) => t.position + t.forward * d;   // tables face the hall (+Z)

                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    log.AppendLine($"  {tables.Length} tables, {lanterns.Length} lanterns; start: rifle unlocked {pwc.IsUnlocked(rifle)}, gun in hand {pwc.CurrentWeapon?.name}");
                }));
                // views: the row of tables from the hall, table 1 close up
                Vector3 mid = (tables[0].position + tables[1].position) * 0.5f;   // the two benches on one side wall
                p.Add((0.8f, () => Put(mid + tables[0].forward * 6f, mid, 10f)));
                p.Add((0.3f, () => Snap("Tables")));
                p.Add((0.6f, () => Put(Front(tables[0], 2.2f) + tables[0].right * 0.2f, tables[0].position, 28f)));
                p.Add((0.3f, () => Snap("Table1")));
                p.Add((0.6f, () => Put(Front(tables[2], 2.2f) + tables[2].right * 0.4f, tables[2].position, 28f)));
                p.Add((0.3f, () => Snap("Table2")));
                // lanterns: from out in the yard, then one close up
                if (lanterns.Length > 0)
                {
                    var l0 = lanterns[0];
                    p.Add((0.8f, () => Put(l0.position + l0.forward * 6f + l0.right * 3f, l0.position, -6f)));   // from the middle of the hall
                    p.Add((0.4f, () => Snap("Lanterns")));
                    p.Add((0.6f, () => Put(l0.position + l0.forward * 2.2f + l0.right * 0.9f, l0.position + l0.forward * 0.55f, -18f)));
                    p.Add((0.4f, () => Snap("LanternClose")));
                }
                // pick-ups: walk up to table 1 (AK + shotgun on it)
                var gunPick = tables[0].GetComponentsInChildren<ZombieRush.World.BasePickup>().FirstOrDefault(b => b.weapon == rifle);
                p.Add((0.8f, () => Put(Front(tables[0], 0.75f) - tables[0].right * 0.3f, tables[0].position, 20f)));
                p.Add((0.3f, () =>
                {
                    log.AppendLine($"  at table 1: rifle unlocked {pwc.IsUnlocked(rifle)}, in hand {pwc.CurrentWeapon?.name}, AK on the table shown {(gunPick != null && gunPick.display != null && gunPick.display.activeSelf)}");
                    Snap("TakeGun");
                }));
                // ammo box: rifle reserve lowered, then the rifle box on table 1
                var box = tables[0].GetComponentsInChildren<ZombieRush.World.AmmoPickup>().FirstOrDefault(a => a.weapon == rifle);
                int before = 0;
                p.Add((0.3f, () =>
                {
                    Put(sbase.Center + (sbase.Center - tables[0].position).normalized * 3f, sbase.Center, 0f);   // step away first
                    inv.TakeReserveAmmo(rifle, inv.GetReserveAmmo(rifle) - 20);
                    before = inv.GetReserveAmmo(rifle);
                }));
                if (box != null)
                {
                    p.Add((0.6f, () => Put(box.transform.position + tables[0].forward * 0.8f - Vector3.up * box.transform.position.y + Vector3.up * tables[0].position.y, box.transform.position, 25f)));
                    p.Add((0.25f, () =>
                    {
                        log.AppendLine($"  rifle ammo box: reserve {before} -> {inv.GetReserveAmmo(rifle)}, box shown {(box.display != null && box.display.activeSelf)}");
                        Snap("AmmoToast");
                    }));
                }
                // a zombie-style drop out in the hall
                ZombieRush.World.AmmoPickup drop = null;
                p.Add((0.5f, () =>
                {
                    Put(sbase.Center, sbase.Center + tables[1].forward, 30f);
                    inv.TakeReserveAmmo(rifle, inv.GetReserveAmmo(rifle) - 10);
                    before = inv.GetReserveAmmo(rifle);
                    drop = ZombieRush.World.AmmoPickup.SpawnDrop(sbase.Center + tables[1].forward * 2.6f, rifle, 22);
                    log.AppendLine($"  drop spawned {(drop != null ? drop.name : "NULL")} (rifle.ammoPack {(rifle.ammoPack != null ? rifle.ammoPack.name : "null")})");
                }));
                p.Add((0.6f, () => Snap("Drop")));
                p.Add((0.5f, () => Put(sbase.Center + tables[1].forward * 2.6f, sbase.Center + tables[1].forward * 5f, 10f)));
                p.Add((0.4f, () => log.AppendLine($"  drop picked: reserve {before} -> {inv.GetReserveAmmo(rifle)}, drop gone {drop == null}")));
                return p;
            }

            if (mode == "hud")
            {
                // Zombie health bars and damage numbers: real Game view captures (the overlay canvas
                // is not in camera renders). Single hits, a merged 8-pellet shotgun shot, a kill, then the fade.
                var crowd = new List<ZombieRush.Zombie.ZombieHealth>();
                void HudStatus(string tag)
                {
                    var ui = ZombieRush.UI.ZombieOverheadUI.Instance;
                    var sb = new StringBuilder($"  {tag}: overlay {(ui != null ? "yes" : "MISSING")}");
                    if (ui != null)
                    {
                        int bars = 0, pops = 0;
                        foreach (Transform t in ui.barTemplate.parent) if (t.gameObject.activeSelf && t != ui.barTemplate) bars++;
                        foreach (Transform t in ui.popupTemplate.transform.parent) if (t.gameObject.activeSelf && t != ui.popupTemplate.transform) pops++;
                        sb.Append($", bars shown {bars}, numbers shown {pops}");
                        foreach (Transform t in ui.popupTemplate.transform.parent)
                            if (t.gameObject.activeSelf && t != ui.popupTemplate.transform) sb.Append($" [{t.GetComponent<UnityEngine.UI.Text>().text}]");
                    }
                    foreach (var z in crowd) sb.Append($" | {z.name}: {z.CurrentHealth:0}/{z.MaxHealth:0}{(z.IsDead ? " DEAD" : "")}");
                    log.AppendLine(sb.ToString());
                }
                void GameShot(string name)
                {
                    Directory.CreateDirectory(Folder);
                    ScreenCapture.CaptureScreenshot($"{Folder}/Play_{name}.png");
                }
                p.Add((0.8f, () => MoveToOpenSpot(switcher.transform, true)));
                p.Add((0.5f, () =>
                {
                    var plan2 = new[] { ("Wanderer", 7f, -18f), ("Runner", 10f, 14f), ("Horror", 13f, 0f) };
                    foreach (var (n, dist, ang) in plan2)
                    {
                        var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Zombie_{n}.prefab");
                        Vector3 f = Quaternion.Euler(0f, ang, 0f) * Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                        Vector3 pos = switcher.transform.position + f * dist;
                        if (Physics.Raycast(pos + Vector3.up * 20f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
                        var z = Object.Instantiate(pf, pos, Quaternion.LookRotation(-f, Vector3.up));
                        z.name = n;
                        var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                        var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.enabled = false; // stand still for the pictures
                        crowd.Add(z.GetComponent<ZombieRush.Zombie.ZombieHealth>());
                    }
                }));
                p.Add((0.6f, () => { GameShot("Hud_0_Full"); HudStatus("full health"); }));
                p.Add((0.05f, () => { foreach (var z in crowd) z.TakeDamage(25f); }));
                p.Add((0.12f, () => { GameShot("Hud_1_Hit"); HudStatus("each hit for 25"); }));
                p.Add((0.05f, () => { for (int k = 0; k < 8; k++) crowd[2].TakeDamage(12f); })); // one shotgun shot: 8 pellets, same frame
                p.Add((0.12f, () => { GameShot("Hud_2_Shotgun"); HudStatus("Horror hit by 8 pellets x 12"); }));
                p.Add((0.05f, () => crowd[0].TakeDamage(500f)));
                p.Add((0.12f, () => { GameShot("Hud_3_Kill"); HudStatus("Wanderer killed"); }));
                p.Add((0.8f, () => { GameShot("Hud_4_Drain"); HudStatus("after 0.8 s"); }));
                p.Add((1.2f, () => HudStatus("after 2 s")));
                return p;
            }

            if (mode == "burst")
            {
                // The Bloater (BellyBurst): 1) one walks at the player from 10 m with its AI on, swells and bursts
                // (player health logged, shots every 0.3 s); 2) a second one is shot dead with a Wanderer beside it:
                // it must still burst and hurt the Wanderer. Shots Burst_<nn>.png and Burst_Kill_<n>.png.
                var ph = switcher.GetComponent<PlayerHealth>();
                GameObject b1 = null, b2 = null, w = null;
                string St(GameObject go)
                {
                    if (go == null) return "removed";
                    var h = go.GetComponent<ZombieRush.Zombie.ZombieHealth>();
                    var bb = go.GetComponent<ZombieRush.Zombie.BellyBurst>();
                    var a = go.GetComponentInChildren<Animator>();
                    var ci = a != null ? a.GetCurrentAnimatorClipInfo(0) : null;
                    float d = Vector3.Distance(new Vector3(go.transform.position.x, 0f, go.transform.position.z), new Vector3(switcher.transform.position.x, 0f, switcher.transform.position.z));
                    bool shown = go.GetComponentsInChildren<Renderer>().Any(r => r.enabled);
                    return $"{d:0.0} m, hp {(h != null ? h.CurrentHealth : 0f):0}, {(ci != null && ci.Length > 0 ? ci[0].clip.name : "-")}{(bb != null && bb.IsSwelling ? ", SWELLING" : "")}{(h != null && h.IsDead ? ", DEAD" : "")}{(shown ? "" : ", body hidden (burst)")}";
                }
                void Status(string tag) => log.AppendLine($"  {tag}: player hp {(ph != null ? ph.CurrentHealth : -1f):0} | bloater1 {St(b1)}{(b2 != null || w != null ? $" | bloater2 {St(b2)} | wanderer {St(w)}" : "")}");
                GameObject SpawnAt(string n, Vector3 pos, Vector3 face)
                {
                    if (Physics.Raycast(pos + Vector3.up * 20f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
                    var z = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Zombie_{n}.prefab"), pos, Quaternion.LookRotation(face, Vector3.up));
                    var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                    return z;
                }
                p.Add((0.8f, () =>
                {
                    MoveToOpenSpot(switcher.transform, true);
                    var sbase = ZombieRush.World.SafeBase.Instance;
                    if (sbase != null)
                    {
                        Vector3 away = switcher.transform.position - sbase.Center; away.y = 0f;
                        if (away.sqrMagnitude > 0.01f) switcher.transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
                    }
                }));
                p.Add((0.5f, () =>
                {
                    if (ph != null) ph.FullHeal();
                    Vector3 f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    b1 = SpawnAt("Bloater", switcher.transform.position + f * 10f, -f);
                    Status("spawned");
                }));
                for (int k = 0; k < 26; k++)
                {
                    int f = k;
                    p.Add((0.3f, () => { Shot(cam, $"Burst_{f:00}"); if (b1 != null && f % 3 == 0) Side(b1.transform, $"Burst_Side_{f:00}", 70f); Status($"t{f:00}"); }));
                }
                p.Add((0.5f, () =>
                {
                    if (ph != null) ph.FullHeal();
                    Vector3 f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    Vector3 r = Vector3.Cross(Vector3.up, f);
                    b2 = SpawnAt("Bloater", switcher.transform.position + f * 9f, -f);
                    w = SpawnAt("Wanderer", switcher.transform.position + f * 9f + r * 1.2f, -f);
                    foreach (var go in new[] { b2, w }) { var ai = go.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.enabled = false; }
                    Status("second pair spawned (AI off)");
                }));
                p.Add((0.6f, () => { b2.GetComponent<ZombieRush.Zombie.ZombieHealth>().TakeDamage(1000f); Status("bloater2 shot dead"); }));
                for (int k = 0; k < 4; k++) { int f = k; p.Add((0.15f, () => { Shot(cam, $"Burst_Kill_{f}"); Status($"kill{f}"); })); }
                p.Add((1.0f, () => Status("later")));
                return p;
            }

            if (mode == "fight")
            {
                // A real fight: 2 Wanderers, 2 Runners and a Horror come at the player with their AI on.
                // Third-person shots and a status line every 0.6 s; then they are shot (hit, then killed).
                var crowd = new List<(string name, GameObject go)>();
                var ph = switcher.GetComponent<PlayerHealth>();
                var lastDist = new Dictionary<string, float>();
                void Status(string tag)
                {
                    var sb = new StringBuilder($"  {tag}: player hp {(ph != null ? ph.CurrentHealth : -1f):0}");
                    foreach (var (n, go) in crowd)
                    {
                        if (go == null) { sb.Append($" | {n}: removed"); continue; }
                        var h = go.GetComponent<ZombieRush.Zombie.ZombieHealth>();
                        var a = go.GetComponentInChildren<Animator>();
                        var ci = a != null ? a.GetCurrentAnimatorClipInfo(0) : null;
                        var cc = go.GetComponent<CharacterController>();
                        float d = Vector3.Distance(new Vector3(go.transform.position.x, 0f, go.transform.position.z), new Vector3(switcher.transform.position.x, 0f, switcher.transform.position.z));
                        string clip = ci != null && ci.Length > 0 ? ci[0].clip.name : "-";
                        var zai = go.GetComponent<ZombieRush.Zombie.ZombieAI>();
                        sb.Append($" | {n}: {d:0.0} m, {clip}, {(cc != null ? new Vector3(cc.velocity.x, 0, cc.velocity.z).magnitude : 0f):0.0} m/s{(h != null && h.IsDead ? ", DEAD" : "")}");
                        if (zai != null && (h == null || !h.IsDead))
                            sb.Append($", route: {zai.RouteNote}, corner {zai.RouteCorner}/{zai.RouteCornerCount} at {Vector3.Distance(go.transform.position, zai.RouteCornerPoint):0.0} m");
                        bool notClosing = lastDist.TryGetValue(n + crowd.FindIndex(c => c.go == go), out var prevD) && prevD - d < 0.3f;
                        lastDist[n + crowd.FindIndex(c => c.go == go)] = d;
                        if (cc != null && (new Vector3(cc.velocity.x, 0, cc.velocity.z).magnitude < 0.3f || notClosing) && d > 4f && (h == null || !h.IsDead))
                        {
                            // Why is it not moving? What is in front, what it stands in, its AI state.
                            var ai = zai;
                            object F(string f) => typeof(ZombieRush.Zombie.ZombieAI).GetField(f, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(ai);
                            Vector3 to = (ai != null ? ai.RouteCornerPoint : switcher.transform.position) - go.transform.position; to.y = 0f;
                            string front = Physics.SphereCast(go.transform.position + Vector3.up, 0.4f, to.normalized, out var fh, 2f, ~0, QueryTriggerInteraction.Ignore)
                                ? $"{fh.collider.name} ({fh.collider.GetType().Name}) at {fh.distance:0.0} m, walk map under it {(UnityEngine.AI.NavMesh.SamplePosition(fh.point, out var nh, 0.4f, UnityEngine.AI.NavMesh.AllAreas) ? $"YES ({Vector3.Distance(nh.position, fh.point):0.00} m)" : "no")}"
                                : "nothing";
                            sb.Append(notClosing ? " [NOT CLOSING IN" : " [STOPPED");
                            var inside = Physics.OverlapCapsule(go.transform.position + Vector3.up * (cc.radius + 0.1f), go.transform.position + Vector3.up * (cc.height - cc.radius), cc.radius * 0.9f, ~0, QueryTriggerInteraction.Ignore)
                                .Where(c => !c.transform.IsChildOf(go.transform)).Select(c => c.name).Distinct().ToArray();
                            sb.Append($": ahead {front}; overlapping {(inside.Length > 0 ? string.Join(",", inside) : "none")}; grounded {cc.isGrounded}; escape {F("escapeTimer"):0.0}, fails {F("failedEscapes")}, guarding {F("guarding")}, ai on {ai.enabled}]");
                        }
                    }
                    log.AppendLine(sb.ToString());
                }
                p.Add((0.8f, () =>
                {
                    MoveToOpenSpot(switcher.transform, true);
                    // Face away from the base, so the zombies come from open street.
                    var sbase = ZombieRush.World.SafeBase.Instance;
                    if (sbase != null)
                    {
                        Vector3 away = switcher.transform.position - sbase.Center; away.y = 0f;
                        if (away.sqrMagnitude > 0.01f) switcher.transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
                    }
                    log.AppendLine($"  player outside base: {(sbase == null || !sbase.Contains(switcher.transform.position) ? "yes" : "NO")}");
                    // Which walk map is loaded, where it lies, and how far the nearest walkable spot is.
                    var tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
                    var nb = new Bounds(tri.vertices.Length > 0 ? tri.vertices[0] : Vector3.zero, Vector3.zero);
                    foreach (var v in tri.vertices) nb.Encapsulate(v);
                    var anm = Object.FindAnyObjectByType<ZombieRush.World.ArenaNavMesh>();
                    Vector3 pp = switcher.transform.position;
                    string near = UnityEngine.AI.NavMesh.SamplePosition(pp, out var nh2, 60f, UnityEngine.AI.NavMesh.AllAreas)
                        ? $"{nh2.position} ({Vector3.Distance(nh2.position, pp):0.0} m away)" : "none within 60 m";
                    log.AppendLine($"  walk map: component {(anm != null ? $"{anm.name}, data {(anm.data != null ? anm.data.name : "NONE")}, enabled {anm.isActiveAndEnabled}" : "MISSING")}, ready {ZombieRush.World.ArenaNavMesh.Ready}, " +
                                   $"{tri.vertices.Length} verts / {tri.indices.Length / 3} tris, bounds min {nb.min} max {nb.max}; player at {pp}, nearest walkable {near}");
                }));
                p.Add((0.5f, () =>
                {
                    if (ph != null) ph.FullHeal();
                    var plan2 = new[] { ("Wanderer", 14f, -30f), ("Wanderer", 16f, 25f), ("Runner", 24f, -10f), ("Runner", 26f, 15f), ("Horror", 18f, 0f) };
                    foreach (var (n, dist, ang) in plan2)
                    {
                        var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Zombie_{n}.prefab");
                        Vector3 f = Quaternion.Euler(0f, ang, 0f) * Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                        Vector3 pos = switcher.transform.position + f * dist;
                        if (Physics.Raycast(pos + Vector3.up * 20f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
                        // Same rule as real waves: open ground with a full walking route to the player.
                        var zm = ZombieRush.World.ZoneManager.Instance;
                        if (zm != null && ZombieRush.World.ArenaSpawn.TryNear(pos, zm.Shape, switcher.transform.position, out var good, 8f, 30)) pos = good;
                        else log.AppendLine($"  {n}: no good spawn near {pos} ({ZombieRush.World.ArenaSpawn.LastReject}), placed anyway");
                        var z = Object.Instantiate(pf, pos, Quaternion.LookRotation(-f, Vector3.up));
                        var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                        crowd.Add((n, z));
                    }
                    Status("spawned");
                }));
                for (int k = 0; k < 12; k++)
                {
                    int f = k;
                    p.Add((0.6f, () => { Shot(cam, $"Fight_{f:00}"); Status($"t{f:00}"); }));
                }
                // Shoot each one: a hit first (flinch), then enough to kill.
                p.Add((0.3f, () => { foreach (var (n, go) in crowd) if (go != null) go.GetComponent<ZombieRush.Zombie.ZombieHealth>().TakeDamage(10f); Status("all hit once"); }));
                p.Add((0.25f, () => { Shot(cam, "Fight_Hit"); Status("after hit"); }));
                p.Add((0.6f, () => { foreach (var (n, go) in crowd) if (go != null) go.GetComponent<ZombieRush.Zombie.ZombieHealth>().TakeDamage(1000f); Status("all killed"); }));
                for (int k = 0; k < 4; k++) { int f = k; p.Add((0.5f, () => { Shot(cam, $"Fight_Dead{f}"); Status($"dead{f}"); })); }
                p.Add((2.5f, () => Status("later")));
                return p;
            }

            if (mode == "gatesin" || mode == "gatesroof")
            {
                // Power down with the player in the hall: where the zombies go and why (route notes, walk map at the player).
                var sbase = ZombieRush.World.SafeBase.Instance;
                var ph = switcher.GetComponent<PlayerHealth>();
                System.Action<Vector3> put = pos =>
                {
                    if (Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.down, out var g, 4f, ~0, QueryTriggerInteraction.Ignore)) pos = g.point;   // short probe: a tall one lands on the hall roof
                    var cc = switcher.GetComponent<CharacterController>();
                    cc.enabled = false; switcher.transform.position = pos + Vector3.up * 0.05f; cc.enabled = true;
                };
                System.Action<string> zs = tag =>
                {
                    bool snap = ZombieRush.World.ArenaNavMesh.TrySnap(ph.transform.position, out var at, 3f);
                    log.AppendLine($"  [{tag}] player {ph.transform.position} hp={ph.CurrentHealth:0} walkMapAtPlayer={snap} {at} powerDown={ZombieRush.World.BaseGates.PowerIsDown}");
                    foreach (var z in ZombieRush.Zombie.ZombieHealth.Active)
                    {
                        if (z == null || z.IsDead) continue;
                        var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>();
                        log.AppendLine($"     {z.name} at {z.transform.position} d={Vector3.Distance(z.transform.position, ph.transform.position):0.0} in={sbase.Contains(z.transform.position)} guard={ai.IsGuarding} route='{ai.RouteNote}'");
                    }
                };
                p.Clear();
                p.Add((1.0f, () => MoveToOpenSpot(switcher.transform, true)));
                if (mode == "gatesroof")
                    p.Add((1.0f, () =>
                    {
                        // on the hall roof: the first surface straight down from high above the start point
                        var top = sbase.playerStart.position + Vector3.up * 30f;
                        if (Physics.Raycast(top, Vector3.down, out var r, 40f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            var cc = switcher.GetComponent<CharacterController>();
                            cc.enabled = false; switcher.transform.position = r.point + Vector3.up * 0.05f; cc.enabled = true;
                        }
                    }));
                else p.Add((1.0f, () => put(sbase.playerStart.position)));
                p.Add((14f, () => zs("sealed")));
                for (int i = 1; i <= 6; i++) { int k = i; p.Add((8f, () => zs($"{k * 8} s later"))); }
                p.Add((0.5f, () => { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Play_Gates_inside.png"); zs("end"); }));
                return p;
            }

            if (mode == "gates")
            {
                // Base gates (BaseGates): step out -> gates open, then seal with the player outside (locked out, power on);
                // walking in puts the player back out; clear the wave -> open again; stay inside at the seal -> UV power down.
                var gates = ZombieRush.World.BaseGates.Instance;
                var sbase = ZombieRush.World.SafeBase.Instance;
                var ph = switcher.GetComponent<PlayerHealth>();
                var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>();
                var gc0 = ZombieRush.World.GateCurrent.All.Count > 0 ? ZombieRush.World.GateCurrent.All[0] : null;
                var gui = Object.FindAnyObjectByType<ZombieRush.UI.GateStatusUI>();
                System.Action<string> st = tag =>
                {
                    int zin = 0, zall = 0; float near = 999f;
                    foreach (var z in ZombieRush.Zombie.ZombieHealth.Active)
                    {
                        if (z == null || z.IsDead) continue;
                        zall++; if (sbase.Contains(z.transform.position)) zin++;
                        near = Mathf.Min(near, Vector3.Distance(z.transform.position, ph.transform.position));
                    }
                    float light = gc0 != null && gc0.glow != null ? gc0.glow.intensity : -1f;
                    log.AppendLine($"  [{tag}] gates={gates.Phase} left={gates.SecondsLeft:0.0} warn={gates.Warning} powerDown={gates.PowerDown} " +
                                   $"wave={wm.CurrentWave} remaining={wm.RemainingInWave} inBase={ph.InSafeBase} lockedOut={ph.LockedOut} protected={ph.Protected} " +
                                   $"fireOK={ZombieRush.World.SafeBase.FiringAllowedAt(ph.transform.position)} hp={ph.CurrentHealth:0} light={light:0.0} " +
                                   $"zombies={zall} zInBase={zin} nearest={near:0.0} hud='{(gui != null ? gui.label.text : "-")}' hudAlpha={(gui != null ? gui.group.alpha : -1f):0.00}");
                };
                System.Action<string> hud = n => { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Play_Gates_{n}.png"); };
                System.Action killAll = () => { foreach (var z in ZombieRush.Zombie.ZombieHealth.Active.ToArray()) if (z != null && !z.IsDead) z.TakeDamage(100000f); };
                System.Action<Vector3> put = pos =>
                {
                    if (Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.down, out var g, 4f, ~0, QueryTriggerInteraction.Ignore)) pos = g.point;   // short probe: a tall one lands on the hall roof
                    var cc = switcher.GetComponent<CharacterController>();
                    cc.enabled = false; switcher.transform.position = pos + Vector3.up * 0.05f; cc.enabled = true;
                };

                p.Clear();   // no open-spot move first: that can step out of the base and start the fight early
                p.Add((0.5f, () => { st("start, inside"); }));
                p.Add((1.0f, () => { MoveToOpenSpot(switcher.transform, true); st("stepped out"); }));
                p.Add((4.0f, () => { st("first window"); hud("1_closing"); }));
                p.Add((7.5f, () => st("after seal (expect sealed, power on, locked out)")));
                p.Add((0.5f, () => { hud("2_sealed"); put(sbase.playerStart.position); st("teleported deep inside, same frame"); }));
                p.Add((0.5f, () => st("next frames (expect pushed out, inBase=False)")));
                p.Add((0.5f, () => { put(sbase.EdgePoint(ph.transform.position, -0.5f)); st("half a metre inside the edge"); }));
                p.Add((0.5f, () => st("next frames (expect pushed out)")));
                for (int i = 0; i < 12; i++) { int k = i; p.Add((1.5f, () => { killAll(); if (k % 4 == 0) st($"clearing wave {k}"); })); }
                p.Add((1.0f, () => st("wave cleared (expect open 20, lockedOut=False)")));
                p.Add((1.0f, () => { put(sbase.playerStart.position); st("back inside the hall"); }));
                p.Add((3.0f, () => { st("open, inside"); hud("3_open"); }));
                p.Add((15.5f, () => st("about to seal")));
                p.Add((1.0f, () => st("sealed with player inside (expect powerDown=True, protected=False, fireOK=True)")));
                p.Add((2.5f, () => { st("power failed, lamps dark"); hud("4_powerdown"); }));
                for (int i = 0; i < 6; i++) p.Add((5f, () => st("zombies coming in")));
                p.Add((0.5f, () => { killAll(); st("done"); }));
                return p;
            }

            if (mode == "breach")
            {
                // The zombie spawn "ground breach": two zombies surface 6-9 m in front of the player (third person);
                // shots as the ground tears open, while they climb out and as the scar fades.
                var crowd = new List<GameObject>();
                p.Add((0.5f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) { wm.StopAllCoroutines(); wm.enabled = false; }
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    MoveToOpenSpot(switcher.transform, true);
                    switcher.SetView(CharacterView.ThirdPerson);
                    var ph0 = switcher.GetComponent<PlayerHealth>(); if (ph0 != null) ph0.enabled = false;
                    var pads = wm != null ? wm.spawnPoints.Count(t => t != null && t.GetComponentsInChildren<Renderer>().Any(r => r.enabled)) : -1;
                    log.AppendLine($"  old spawn discs still drawn: {pads}");
                }));
                p.Add((0.6f, () =>
                {
                    Vector3 f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized, rt = Vector3.Cross(Vector3.up, f);
                    foreach (var (n, off) in new[] { ("Wanderer", f * 7f - rt * 1.8f), ("Horror", f * 9f + rt * 2.5f) })
                    {
                        var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Zombie_{n}.prefab");
                        Vector3 pos = switcher.transform.position + off;
                        if (Physics.Raycast(pos + Vector3.up * 20f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
                        var z = Object.Instantiate(pf, pos, Quaternion.LookRotation(-f, Vector3.up));
                        var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.enabled = false;
                        (z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>() ?? z.AddComponent<ZombieRush.Zombie.ZombieSpawnRise>()).Begin(pos);
                        crowd.Add(z);
                    }
                }));
                foreach (var (dt, tag) in new[] { (0.12f, "0_tear"), (0.25f, "1_open"), (0.35f, "2_rising"), (0.6f, "3_out"), (1.2f, "4_cooling"), (1.5f, "5_scar"), (1.3f, "6_gone") })
                {
                    string tg = tag;
                    p.Add((dt, () => { Shot(cam, $"Breach_{tg}"); foreach (var z in crowd) if (z != null) { var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.enabled = false; } }));
                }
                p.Add((0.1f, () => { foreach (var z in crowd) if (z != null) Object.Destroy(z); }));
                return p;
            }

            if (mode == "chase")
            {
                // Far-off zombies chasing a player who walks away and strafes (user: "zombies move randomly instead
                // of following, like something pulls them, mostly when the player is far"). Per zombie: frames
                // walking more than 70 deg off its route, sideways escapes started, and how many the OLD rule
                // (must get 0.6 m closer to the player every 2 s) would have fired.
                var crowd = new List<(string name, GameObject go)>();
                var ph = switcher.GetComponent<PlayerHealth>();
                var stats = new Dictionary<GameObject, (int frames, int off, int escapes, int oldRule, float startD, float winD, float winT, bool esc)>();
                System.Action<ScriptableRenderContext, Camera> rec = (ctx, c) =>
                {
                    if (c != cam) return;
                    foreach (var (n, go) in crowd)
                    {
                        if (go == null || !stats.TryGetValue(go, out var s)) continue;
                        var ai = go.GetComponent<ZombieRush.Zombie.ZombieAI>(); var cc = go.GetComponent<CharacterController>();
                        Vector3 v = cc.velocity; v.y = 0f;
                        Vector3 to = ai.RouteCornerPoint - go.transform.position; to.y = 0f;
                        float d = Vector3.Distance(new Vector3(go.transform.position.x, 0, go.transform.position.z), new Vector3(switcher.transform.position.x, 0, switcher.transform.position.z));
                        s.frames++;
                        if (v.magnitude > 0.3f && to.sqrMagnitude > 0.04f && Vector3.Angle(v, to) > 70f && d > 5f) s.off++;
                        float esc = (float)typeof(ZombieRush.Zombie.ZombieAI).GetField("escapeTimer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(ai);
                        if (esc > 0f && !s.esc)
                        {
                            s.escapes++;
                            string ahead = to.sqrMagnitude > 0.01f && Physics.SphereCast(go.transform.position + Vector3.up, 0.4f, to.normalized, out var fh, 2f, ~0, QueryTriggerInteraction.Ignore)
                                ? $"{fh.collider.name} at {fh.distance:0.0} m" : "nothing";
                            log.AppendLine($"    {n} escape at {Time.time:0.0}s: {d:0.0} m from player, speed {v.magnitude:0.00} m/s, route corner {ai.RouteCorner}/{ai.RouteCornerCount} {to.magnitude:0.0} m away, ahead: {ahead}");
                        }
                        s.esc = esc > 0f;
                        s.winT += Time.deltaTime;
                        if (d < 6f) { s.winT = 0f; s.winD = d; }
                        else if (s.winT >= 2f) { if (s.winD - d < 0.6f) s.oldRule++; s.winT = 0f; s.winD = d; }
                        stats[go] = s;
                    }
                };
                p.Add((0.5f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) { wm.StopAllCoroutines(); wm.enabled = false; }
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    MoveToOpenSpot(switcher.transform, true);
                    var sbase = ZombieRush.World.SafeBase.Instance;
                    if (sbase != null)
                    {
                        Vector3 away = switcher.transform.position - sbase.Center; away.y = 0f;
                        if (away.sqrMagnitude > 0.01f) switcher.transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
                    }
                }));
                p.Add((0.5f, () =>
                {
                    if (ph != null) ph.FullHeal();
                    var plan2 = new[] { ("Wanderer", 26f, 160f), ("Wanderer", 30f, -150f), ("Horror", 28f, 180f), ("Ghoul", 32f, 135f), ("Runner", 34f, -135f), ("Wanderer", 25f, 110f) };
                    foreach (var (n, dist, ang) in plan2)
                    {
                        var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Zombie_{n}.prefab");
                        if (pf == null) { log.AppendLine($"  no prefab Zombie_{n}"); continue; }
                        Vector3 f = Quaternion.Euler(0f, ang, 0f) * Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                        Vector3 pos = switcher.transform.position + f * dist;
                        if (Physics.Raycast(pos + Vector3.up * 20f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
                        var zm = ZombieRush.World.ZoneManager.Instance;
                        if (zm != null && ZombieRush.World.ArenaSpawn.TryNear(pos, zm.Shape, switcher.transform.position, out var good, 8f, 30)) pos = good;
                        var z = Object.Instantiate(pf, pos, Quaternion.LookRotation(-f, Vector3.up));
                        var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                        crowd.Add((n, z));
                        float d0 = Vector3.Distance(pos, switcher.transform.position);
                        stats[z] = (0, 0, 0, 0, d0, d0, 0f, false);
                    }
                    RenderPipelineManager.beginCameraRendering += rec;
                }));
                foreach (var (dir, secs) in new[] { (new Vector2(0f, 0.5f), 3f), (new Vector2(1f, 0f), 3f), (new Vector2(-1f, 0f), 3f), (new Vector2(0f, 1f), 3f) })
                {
                    var dd = dir;
                    p.Add((secs, () => { if (ph != null) ph.FullHeal(); ZombieRush.Core.GameInput.SetTouchMove(dd); }));
                }
                p.Add((0.2f, () =>
                {
                    ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero);
                    RenderPipelineManager.beginCameraRendering -= rec;
                    foreach (var (n, go) in crowd)
                    {
                        if (go == null || !stats.TryGetValue(go, out var s)) continue;
                        var ai = go.GetComponent<ZombieRush.Zombie.ZombieAI>();
                        float d = Vector3.Distance(go.transform.position, switcher.transform.position);
                        log.AppendLine($"  {n}: {s.startD:0} -> {d:0} m, off its route {100f * s.off / Mathf.Max(1, s.frames):0}% of {s.frames} frames, sideways escapes {s.escapes} (old rule would have fired {s.oldRule}), route {ai.RouteNote}");
                    }
                    foreach (var (n, go) in crowd) if (go != null) Object.Destroy(go);
                }));
                return p;
            }

            if (mode.StartsWith("attackseq:"))
            {
                // One zombie held 3 m in front of the player, AI off: films its attack every 0.1 s from the
                // side (Seq_<Name>_Attack_<nn>.png) and notes which frame its damage lands on (attackHitDelay).
                string nm = mode.Substring(mode.IndexOf(':') + 1);
                GameObject z = null; float t0 = 0f;
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) { wm.StopAllCoroutines(); wm.enabled = false; }
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Zombie_{nm}.prefab");
                    Vector3 f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    z = Object.Instantiate(pf, switcher.transform.position + f * 3f, Quaternion.LookRotation(-f, Vector3.up));
                    z.name = "Zombie (ATTACKSEQ)";
                    var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                    var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.enabled = false;
                    var cc = z.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
                    switcher.transform.position -= f * 2.5f;     // player out of the shot
                }));
                p.Add((1.0f, () => { var h = z.GetComponent<ZombieRush.Zombie.ZombieHealth>(); h.Anim.SetSpeed(0f); }));
                p.Add((0.05f, () =>
                {
                    var h = z.GetComponent<ZombieRush.Zombie.ZombieHealth>();
                    h.Anim.TriggerAttack(); t0 = Time.time;
                    log.AppendLine($"{nm}: attack started, damage lands at {h.Config.attackHitDelay:0.00} s (frame {Mathf.RoundToInt(h.Config.attackHitDelay / 0.1f):00})");
                }));
                for (int k = 0; k <= 18; k++)
                {
                    int kk = k;
                    p.Add((0.1f, () =>
                    {
                        Side(z.transform, $"Seq_{nm}_Attack_{kk:00}", 70f);
                        var an = z.GetComponentInChildren<Animator>();
                        var st = an.GetCurrentAnimatorStateInfo(0);
                        log.AppendLine($"  frame {kk:00} at {Time.time - t0:0.00} s: state {(st.IsName("Attack") ? "Attack" : st.IsName("Idle") ? "Idle" : st.shortNameHash.ToString())} {st.normalizedTime:0.00}");
                    }));
                }
                p.Add((0.1f, () => { if (z != null) Object.Destroy(z); }));
                return p;
            }

            if (mode == "uishots2")
            {
                // every Survivor's Kit screen as a Game view capture
                void Shot2(string n)
                {
                    Directory.CreateDirectory(Folder);
                    ScreenCapture.CaptureScreenshot($"{Folder}/UI_{n}.png");
                    // zombies would kill the player between shots and end the match early
                    foreach (var z in ZombieRush.Zombie.ZombieHealth.Active.ToArray()) if (z != null) z.Kill(false);
                    UnityEditorInternal.InternalEditorUtility.RepaintAllViews();   // the capture is written on the Game view's next paint
                }
                var gm = ZombieRush.Core.GameManager.Instance;
                p.Add((1.5f, () => { ZombieRush.Core.GameSettings.ControlsOverride = ZombieRush.Core.ControlScheme.KeyboardMouse; switcher.SetView(CharacterView.FirstPerson); }));
                p.Add((1.0f, () => { ZombieRush.Core.GameEvents.RaiseWaveAnnounced(4); }));
                p.Add((0.6f, () => Shot2("Banner")));
                p.Add((3.5f, () =>
                {
                    ZombieRush.Core.GameEvents.RaiseWaveStarted(4);
                    ZombieRush.Core.GameEvents.RaiseZombiesRemainingChanged(12);
                    ZombieRush.Core.GameEvents.RaiseCoinsChanged(120);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.TakeDamage(28f);
                }));
                p.Add((1.0f, () => Shot2("HUD_PC")));
                p.Add((0.5f, () => { var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.TakeDamage(50f); }));
                p.Add((1.0f, () => Shot2("HUD_PC_Hurt")));
                p.Add((1.5f, () => { var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) { if (ph.IsDead) ph.Revive(); ph.FullHeal(); } ZombieRush.Core.GameSettings.ControlsOverride = ZombieRush.Core.ControlScheme.Touch; }));
                p.Add((2.0f, () => Shot2("HUD_Touch")));
                p.Add((2.0f, () => { ZombieRush.Core.GameSettings.ControlsOverride = ZombieRush.Core.ControlScheme.KeyboardMouse; planPaused = true; ZombieRush.Core.GameManager.Instance.TogglePause(); }));
                p.Add((2.0f, () =>
                {
                    var kf = Object.FindAnyObjectByType<ZombieRush.UI.KillFeedUI>(FindObjectsInactive.Include);
                    log.AppendLine($"  pause shot: state {ZombieRush.Core.GameManager.Instance.State}, timeScale {Time.timeScale}, kill feed shown {(kf != null && kf.root.gameObject.activeInHierarchy)}");
                    Shot2("Pause");
                }));
                p.Add((2.0f, () => { }));
                p.Add((0.3f, () => { var o = Object.FindAnyObjectByType<ZombieRush.UI.OptionsMenuUI>(FindObjectsInactive.Include); if (o != null) o.Open(); }));
                p.Add((2.0f, () => Shot2("Options")));
                p.Add((2.0f, () => { }));
                p.Add((0.3f, () => { var o = Object.FindAnyObjectByType<ZombieRush.UI.OptionsMenuUI>(FindObjectsInactive.Include); if (o != null) o.Close(); planPaused = false; ZombieRush.Core.GameManager.Instance.Resume(); }));
                p.Add((0.5f, () => { gm.autoRestartDelay = 0f; var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.TakeDamage(99999f); }));   // the game over screen opens on death
                p.Add((2.5f, () => Shot2("GameOver")));
                return p;
            }

            if (mode == "netrelay")
            {
                for (int k = 0; k < 40; k++)
                    p.Add((0f, () =>
                    {
                        if (relayTask != null && !relayTask.IsCompleted) extraWait = 1.0;
                    }));
                p.Add((0.5f, () =>
                {
                    log.Append(relayLog.ToString());
                    log.AppendLine($"relay host: {(relayTask == null ? "not started" : relayTask.IsCompleted ? $"code {relayTask.Result ?? "NONE"}" : "still waiting")}, running {ZombieRush.Net.NetSession.IsRunning}, server {ZombieRush.Net.NetSession.IsServer}, match {(ZombieRush.Net.MatchNet.Instance != null)}");
                }));
                return p;
            }

            if (mode == "nettest")
            {
                // Hosts directly (started before the plan) and waits up to 3 minutes for a client
                // (a Windows build run with -zrjoin 127.0.0.1); then films the client's copy for 30 s.
                bool seen = false;
                for (int k = 0; k < 180; k++)
                    p.Add((0f, () =>
                    {
                        if (seen) return;
                        extraWait = 1.0;   // wait a second per check until the client is in
                        if (ZombieRush.Net.NetPlayer.All.Count >= 2) { seen = true; log.AppendLine($"client joined: {ZombieRush.Net.NetSession.PlayerCount} players"); }
                    }));
                for (int k = 0; k < 15; k++)
                {
                    int kk = k;
                    p.Add((2f, () =>
                    {
                        var other = ZombieRush.Net.NetPlayer.All.Find(n => !n.IsOwner);
                        if (other == null || other.Copy == null) { log.AppendLine($"  t{kk}: no teammate copy (players {ZombieRush.Net.NetPlayer.All.Count})"); return; }
                        var c = other.Copy;
                        var st = other.Current;
                        log.AppendLine($"  t{kk}: teammate at {c.transform.position:F2} (state {st.position:F2}), yaw {st.yaw:0}, pitch {st.pitch:0}, gun {st.weapon}, flags {st.flags}, health {st.health:0}");
                        switcher.transform.position = c.transform.position - c.transform.forward * 4f + c.transform.right * 1.5f;
                        switcher.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(c.transform.position - switcher.transform.position, Vector3.up), Vector3.up);
                        Side(c.transform, $"Net_Teammate_{kk:00}", 60f);
                    }));
                }
                return p;
            }

            if (mode == "fxlook")
            {
                // Close-ups of the effects: blood spray on hits and the blood pool on a kill (a Wanderer),
                // then the Ghoul at range (stands and spits, the goo puddle) and its death burst.
                GameObject z = null; Vector3 f = Vector3.forward;
                GameObject Spawn(string n, float dist, bool aiOn)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Zombie_{n}.prefab");
                    var go = Object.Instantiate(pf, switcher.transform.position + f * dist, Quaternion.LookRotation(-f, Vector3.up));
                    go.name = $"Zombie (FXLOOK {n})";
                    var rz = go.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                    var ai = go.GetComponent<ZombieRush.Zombie.ZombieAI>();
                    if (ai != null) { ai.enabled = aiOn; ai.alwaysHunt = true; }
                    if (!aiOn) { var cc = go.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; }
                    return go;
                }
                void Close(string name, Vector3 at, Vector3 from)
                {
                    var go = new GameObject("FxCam");
                    try
                    {
                        var c = go.AddComponent<Camera>();
                        c.CopyFrom(cam); c.fieldOfView = 40f;
                        var src = cam.GetUniversalAdditionalCameraData(); var dst = c.GetUniversalAdditionalCameraData();
                        dst.renderPostProcessing = src.renderPostProcessing; dst.volumeLayerMask = src.volumeLayerMask;
                        go.transform.position = from; go.transform.LookAt(at);
                        Shot(c, name);
                    }
                    finally { Object.Destroy(go); }
                }
                p.Add((0.8f, () => MoveToOpenSpot(switcher.transform, true)));
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) { wm.StopAllCoroutines(); wm.enabled = false; }
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    z = Spawn("Wanderer", 4f, false);
                }));
                Vector3 Side() => Vector3.Cross(Vector3.up, f).normalized;
                for (int k = 0; k < 4; k++)
                {
                    int kk = k;
                    p.Add((0.5f, () =>
                    {
                        var h = z.GetComponent<ZombieRush.Zombie.ZombieHealth>();
                        Vector3 chest = z.transform.position + Vector3.up * (1.2f + 0.1f * kk) + Side() * 0.1f * (kk - 1.5f);
                        h.TakeHit(5f, true, chest, (chest - (switcher.transform.position + Vector3.up * 1.6f)).normalized);
                    }));
                    p.Add((0.06f, () => Close($"Fx_Blood_{kk}", z.transform.position + Vector3.up * 1.1f, z.transform.position + Side() * 2.6f + Vector3.up * 1.4f - f * 0.6f)));
                }
                p.Add((0.3f, () => { var h = z.GetComponent<ZombieRush.Zombie.ZombieHealth>(); Vector3 chest = z.transform.position + Vector3.up * 1.2f; h.TakeHit(9999f, true, chest, f); }));
                p.Add((1.2f, () => Close("Fx_BloodPool", z.transform.position, z.transform.position - f * 2.2f + Side() * 1.2f + Vector3.up * 2.4f)));
                p.Add((2.0f, () => Close("Fx_BloodPool2", z.transform.position, z.transform.position - f * 2.2f + Side() * 1.2f + Vector3.up * 2.4f)));
                // the Ghoul at range: it must stand and spit, not walk up and claw
                p.Add((0.2f, () => { if (z != null) Object.Destroy(z); z = Spawn("Ghoul", 14f, true); }));
                for (int k = 0; k < 24; k++)
                {
                    int kk = k;
                    p.Add((0.35f, () =>
                    {
                        if (z == null) return;
                        var php = switcher.GetComponent<PlayerHealth>(); if (php != null) php.FullHeal();   // the player must not die mid-test
                        Vector3 d = z.transform.position - switcher.transform.position; d.y = 0f;
                        var an = z.GetComponentInChildren<Animator>();
                        var st = an.GetCurrentAnimatorStateInfo(0);
                        string state = st.IsName("Spit") ? "Spit" : st.IsName("Attack") ? "ATTACK (claw)" : st.IsName("Idle") ? "Idle" : st.IsName("Walk") ? "Walk" : st.IsName("Run") ? "Run" : "other";
                        int globs = Object.FindObjectsByType<ZombieRush.Zombie.AcidGlob>().Length;
                        int puddles = Object.FindObjectsByType<ZombieRush.Zombie.ToxicZone>().Length;
                        log.AppendLine($"  ghoul t{kk * 0.35f:0.0}: {d.magnitude:0.0} m away, {state}, globs {globs}, puddles {puddles}");
                        if (kk % 3 == 0) Close($"Fx_Ghoul_{kk:00}", (z.transform.position + switcher.transform.position) * 0.5f + Vector3.up * 0.5f,
                                              (z.transform.position + switcher.transform.position) * 0.5f + Side() * 9f + Vector3.up * 3f);
                    }));
                }
                p.Add((0.1f, () =>
                {
                    var pz = Object.FindAnyObjectByType<ZombieRush.Zombie.ToxicZone>();
                    if (pz != null) Close("Fx_Puddle", pz.transform.position, pz.transform.position - f * 2.5f + Side() * 1.5f + Vector3.up * 2.2f);
                }));
                // its death: the belly bursts
                p.Add((0.2f, () => { var h = z.GetComponent<ZombieRush.Zombie.ZombieHealth>(); h.TakeHit(9999f, true, z.transform.position + Vector3.up * 1.1f, f); }));
                var burstAt = new[] { 1.35f, 1.5f, 1.65f, 1.9f, 2.4f, 3.4f };
                float prev = 0f;
                foreach (var tt in burstAt)
                {
                    float wait = tt - prev; prev = tt; float lbl = tt;
                    p.Add((wait, () => { if (z != null) Close($"Fx_Burst_{lbl:0.00}", z.transform.position + Vector3.up * 0.8f, z.transform.position + Side() * 4.5f + Vector3.up * 1.8f - f * 1.5f); }));
                }
                p.Add((0.1f, () => { if (z != null) Object.Destroy(z); }));
                return p;
            }

            if (mode == "grenade")
            {
                // A cooked frag throw in first person, filmed from the eyes (Gren_FP_nn) and from above and behind
                // (Gren_Over_nn, shows the arc, the landing and blast rings and the blast). Waves are stopped.
                var g = ZombieRush.Weapons.GrenadeThrower.Local;
                Camera over = null; bool flew = false; int blastShots = 0;
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.StopAllCoroutines();
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) zz.gameObject.SetActive(false);
                    typeof(ZombieRush.Core.WaveUnlocks).GetField("cleared", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, 20);
                    switcher.SetView(CharacterView.FirstPerson);
                    MoveToOpenSpot(switcher.transform, true);
                    var sbase = ZombieRush.World.SafeBase.Instance;
                    if (sbase != null)
                    {
                        Vector3 away = switcher.transform.position - sbase.Center; away.y = 0f;
                        if (away.sqrMagnitude > 0.01f) switcher.transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
                    }
                    SetPitch(player, 0f);
                    over = new GameObject("GrenadeTestOverCam").AddComponent<Camera>();
                    over.enabled = false; over.fieldOfView = 55f; over.nearClipPlane = 0.1f; over.farClipPlane = 300f;
                    g = ZombieRush.Weapons.GrenadeThrower.Local;
                    log.AppendLine($"grenade thrower {(g != null ? "found" : "MISSING")}, grenades open {ZombieRush.Core.WaveUnlocks.GrenadesOpen}");
                }));
                // the whole screen with the HUD (weapon squares with their 1/2/3 and G keycaps)
                p.Add((0.6f, () => { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Gren_Hud.png"); }));
                Vector3 lookAt = Vector3.zero;
                void Over()
                {
                    Vector3 f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    if (g != null && g.Cooking) lookAt = g.PredictedLanding;
                    if (lookAt == Vector3.zero) lookAt = switcher.transform.position + f * 12f;
                    over.transform.position = switcher.transform.position - f * 4f + Vector3.up * 6f + Vector3.Cross(Vector3.up, f) * 3f;
                    over.transform.LookAt(Vector3.Lerp(switcher.transform.position, lookAt, 0.75f));
                }
                p.Add((0.05f, () =>
                {
                    if (g == null) return;
                    Vector3 f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    g.TestThrow((f - Vector3.up * 0.12f).normalized, 2.0f);
                }));
                // the cook: up, pin, ready, holding (shots every 0.1 s)
                for (int k = 0; k < 16; k++) { int fi = k; p.Add((fi < 9 ? 0.15f : 0.03f, () => { if (fi == 8) Time.timeScale = 0.15f; Over(); Shot(cam, $"Gren_FP_{fi:00}"); Shot(over, $"Gren_Over_{fi:00}"); var st0 = typeof(ZombieRush.Weapons.GrenadeThrower).GetField("state", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(g); log.AppendLine($"  {fi:00}: t {Time.time:0.000} state {st0}, cooking {g?.Cooking}, fuse {g?.FuseLeft:0.00}, lands {(g != null && g.Cooking ? Vector3.Distance(g.PredictedLanding, switcher.transform.position) : 0f):0.0} m"); })); }
                // the throw and the flight
                for (int k = 16; k < 30; k++) { int fi = k; p.Add((0.03f, () => { if (fi == 29) Time.timeScale = 1f; Over(); Shot(cam, $"Gren_FP_{fi:00}"); Shot(over, $"Gren_Over_{fi:00}"); if (ZombieRush.Weapons.GrenadeProjectile.All.Count > 0) flew = true;
                    var st = typeof(ZombieRush.Weapons.GrenadeThrower).GetField("state", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(g);
                    var armT = cam.transform.Find("FirstPersonViewmodelCamera/GrenadeArm_FP") ?? cam.transform.Find("GrenadeArm_FP");
                    log.AppendLine($"  {fi:00}: t {Time.time:0.000} scale {Time.timeScale:0.00} state {st}, arm {(armT != null ? armT.gameObject.activeSelf.ToString() : "none")}, flying {ZombieRush.Weapons.GrenadeProjectile.All.Count}"); })); }
                // the blast: wait for it, then a few shots
                for (int k = 0; k < 60; k++)
                {
                    p.Add((0.05f, () =>
                    {
                        if (blastShots >= 6) return;
                        if (ZombieRush.Weapons.GrenadeProjectile.All.Count > 0) { flew = true; return; }
                        if (!flew) return;
                        Over(); Shot(cam, $"Gren_Blast_FP_{blastShots}"); Shot(over, $"Gren_Blast_Over_{blastShots}"); blastShots++;
                    }));
                }
                p.Add((0.1f, () => { Time.timeScale = 1f; if (over != null) Object.Destroy(over.gameObject); log.AppendLine($"blast shots {blastShots}"); }));
                return p;
            }

            if (mode == "boss")
            {
                // The wave-5 boss, spawned through WaveManager's own boss path (pool, network spawn, size, health,
                // speed, rise from the ground), walks up to the player, who cannot die, and swings. Shots every
                // 0.25 s from the player's eyes (Boss_FP_nn) and from the side (Boss_Side_nn).
                var cfg = ZombieRush.Data.BossWaveConfig.Current;
                PlayerHealth ph = null; GameObject boss = null; Camera side = null; GameObject pad = null;
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>();
                    if (wm != null) { wm.StopAllCoroutines(); wm.spawnNearPlayer = false; }
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) zz.gameObject.SetActive(false);
                    ph = switcher.GetComponent<PlayerHealth>();
                    switcher.SetView(CharacterView.FirstPerson);
                    // out in the street, facing away from the base, so the boss has open ground to come over
                    MoveToOpenSpot(switcher.transform, true);
                    var sbase = ZombieRush.World.SafeBase.Instance;
                    if (sbase != null)
                    {
                        Vector3 away = switcher.transform.position - sbase.Center; away.y = 0f;
                        if (away.sqrMagnitude > 0.01f) switcher.transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
                    }
                    log.AppendLine($"  player outside base: {(sbase == null || !sbase.Contains(switcher.transform.position) ? "yes" : "NO")}");
                }));
                p.Add((0.5f, () =>
                {
                    if (ph != null) ph.FullHeal();
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>();
                    Vector3 f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    pad = new GameObject("BossTestPad");
                    pad.transform.position = switcher.transform.position + f * 12f;
                    var spawn = typeof(ZombieRush.Waves.WaveManager).GetMethod("SpawnZombieAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    bool ok = wm != null && spawn != null && (bool)spawn.Invoke(wm, new object[] { pad.transform, cfg.prefab, cfg });
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) if (zz.IsBoss && zz.gameObject.activeInHierarchy) boss = zz.gameObject;
                    side = new GameObject("BossTestSideCam").AddComponent<Camera>();
                    side.enabled = false; side.fieldOfView = 50f; side.nearClipPlane = 0.1f; side.farClipPlane = 300f;
                    log.AppendLine(boss == null ? $"FAILED: boss not spawned (spawn ok {ok})"
                        : $"boss {cfg.bossName}: {cfg.prefab.name} at scale {boss.transform.localScale.x:0.00}, {Vector3.Distance(boss.transform.position, switcher.transform.position):0.0} m away");
                }));
                for (int k = 0; k < 40; k++)
                {
                    int fi = k;
                    p.Add((0.25f, () =>
                    {
                        if (boss == null) return;
                        if (ph != null && ph.CurrentHealth < 60f) ph.FullHeal();
                        Vector3 to = boss.transform.position - switcher.transform.position; to.y = 0f;
                        if (to.sqrMagnitude > 0.01f) switcher.transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
                        // side camera: off to the player's right, framing both
                        Vector3 mid = (boss.transform.position + switcher.transform.position) * 0.5f;
                        Vector3 right = Vector3.Cross(Vector3.up, to.normalized);
                        side.transform.position = mid + right * 9f + Vector3.up * 2.5f;
                        side.transform.LookAt(boss.transform.position + Vector3.up * 2.2f);
                        Shot(cam, $"Boss_FP_{fi:00}");
                        Shot(side, $"Boss_Side_{fi:00}");
                        var a = boss.GetComponentInChildren<Animator>();
                        var ci = a != null ? a.GetCurrentAnimatorClipInfo(0) : null;
                        log.AppendLine($"  {fi:00}: {to.magnitude:0.0} m, clip {(ci != null && ci.Length > 0 ? ci[0].clip.name : "-")}, player hp {(ph != null ? ph.CurrentHealth : -1f):0}");
                    }));
                }
                p.Add((0.1f, () => { if (side != null) Object.Destroy(side.gameObject); if (pad != null) Object.Destroy(pad); }));
                return p;
            }

            if (mode == "reach")
            {
                // Each zombie type walks up to the player (who cannot die): logs the gap between the
                // bodies (capsule edge to edge) where it stops to swing, and when each hit lands.
                PlayerHealth ph = null; float lastHp = 0f;
                GameObject z = null; string zn = "";
                float Gap()
                {
                    if (z == null) return -1f;
                    var d = z.transform.position - switcher.transform.position; d.y = 0f;
                    var zc = z.GetComponent<CharacterController>(); var pc = switcher.GetComponent<CharacterController>();
                    return d.magnitude - (zc != null ? zc.radius : 0f) - (pc != null ? pc.radius * switcher.transform.lossyScale.x : 0f);
                }
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) { wm.StopAllCoroutines(); wm.enabled = false; }
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    ph = switcher.GetComponent<PlayerHealth>();
                }));
                foreach (var name in new[] { "Wanderer", "Runner", "Ghoul", "Horror" })
                {
                    string nm = name;
                    p.Add((0.2f, () =>
                    {
                        foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                        if (ph != null) { ph.FullHeal(); lastHp = ph.CurrentHealth; }
                        var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Zombie_{nm}.prefab");
                        Vector3 f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                        z = Object.Instantiate(pf, switcher.transform.position + f * 6f, Quaternion.LookRotation(-f, Vector3.up));
                        z.name = "Zombie (REACH)"; zn = nm;
                        var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                        var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.alwaysHunt = true;
                        log.AppendLine($"{nm}: spawned 6 m away, reach setting {z.GetComponent<ZombieRush.Zombie.ZombieHealth>().Config.attackReach:0.00} m");
                    }));
                    float minGap = 99f; int hits = 0;
                    for (float t = 0f; t < 7f; t += 0.1f)
                        p.Add((0.1f, () =>
                        {
                            if (z == null || ph == null) return;
                            float g = Gap();
                            if (g >= 0f) minGap = Mathf.Min(minGap, g);
                            if (ph.CurrentHealth < lastHp - 0.01f)
                            {
                                hits++;
                                log.AppendLine($"  hit {hits}: {lastHp - ph.CurrentHealth:0.0} damage with the bodies {g:0.00} m apart");
                                if (ph.CurrentHealth < 30f) ph.FullHeal();
                                lastHp = ph.CurrentHealth;
                            }
                        }));
                    p.Add((0.05f, () => log.AppendLine($"  closest gap {minGap:0.00} m, {hits} hits in 7 s")));
                }
                p.Add((0.1f, () => { if (z != null) Object.Destroy(z); }));
                return p;
            }

            if (mode == "autoreload")
            {
                // Empty each gun's magazine by holding the trigger: it must start reloading by itself and refill.
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    var ph0 = switcher.GetComponent<PlayerHealth>(); if (ph0 != null) ph0.enabled = false;
                }));
                for (int i = 0; i < weapons.weapons.Length; i++)
                {
                    int idx = i;
                    string g = weapons.weapons[idx].name;
                    float emptyAt = 0f;
                    p.Add((0.2f, () => { weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); weapons.RefillAmmo(); }));
                    p.Add((0.8f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire)));
                    // hold the trigger until the magazine is empty (fire rate x magazine, capped)
                    var wd = weapons.weapons[idx].data;
                    float hold = Mathf.Min(6f, wd.magazineSize / Mathf.Max(0.5f, wd.fireRate) + 0.3f);
                    for (float tt = 0f; tt < hold; tt += 0.1f)
                        p.Add((0.1f, () => { if (emptyAt == 0f && weapons.CurrentWeapon.CurrentMagazine == 0) emptyAt = Time.time; }));
                    p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire)));
                    // release the trigger, then watch: reload starts on its own, magazine refills
                    p.Add((0.6f, () =>
                    {
                        var w = weapons.CurrentWeapon;
                        log.AppendLine($"  {g}: magazine {w.CurrentMagazine} / {wd.magazineSize}, emptied {(emptyAt > 0f ? "yes" : "NO")}, reloading {(w.IsReloading ? $"yes ({w.ReloadProgress:0.00})" : "no")}");
                    }));
                    for (float tt = 0.4f; tt < wd.reloadTime + 0.8f; tt += 0.4f)
                    {
                        float at = tt;
                        p.Add((0.4f, () =>
                        {
                            var w = weapons.CurrentWeapon;
                            var inv = switcher.GetComponent<PlayerInventory>();
                            log.AppendLine($"    +{at:0.0} s: {w.name} active {w.isActiveAndEnabled}, magazine {w.CurrentMagazine} / {wd.magazineSize}, reloading {w.IsReloading} ({w.ReloadProgress:0.00}), reserve {(inv != null ? inv.GetReserveAmmo(wd) : -1)}, state {(ZombieRush.Core.GameManager.Instance != null ? ZombieRush.Core.GameManager.Instance.State.ToString() : "-")}, timeScale {Time.timeScale}");
                        }));
                    }
                }
                return p;
            }

            if (mode == "jitter")
            {
                // Shake of the held gun while standing and walking, per rendered frame: the gun's Gun bone in
                // camera space (what the eye sees) and the right hand's distance from it (hand slipping on the grip).
                var samples = new List<(Vector3 gunCam, float handGap, Vector3 camWorld)>();
                var heads = new List<Vector3>(); Transform headBone = null;
                var onScreen = new List<Vector3>(); var camLocal = new List<Vector3>();
                var roots = new List<(Vector3 pos, float yaw, float bodyYaw, float dt)>();
                int inactive = 0, frames = 0; float minW = 1f; string heldName = "";
                Transform gunBone = null, hand = null;
                System.Action<ScriptableRenderContext, Camera> rec = (ctx, c) =>
                {
                    if (c != cam || gunBone == null) return;
                    // first person: as the eye sees it; third person: on the body (the camera trails and dodges walls)
                    Transform refT = switcher.IsThirdPerson ? switcher.transform : cam.transform;
                    var bodyT = Object.FindAnyObjectByType<CharacterViewMode>().transform;
                    var bgp = Object.FindAnyObjectByType<BodyGunPose>(); var ar = Object.FindAnyObjectByType<WeaponAimRig>();
                    frames++; if (bgp == null || !bgp.Active) inactive++; if (ar != null) { minW = Mathf.Min(minW, ar.HoldWeight); heldName = ar.HeldGun != null ? ar.HeldGun.name : "none"; }
                    if (ar != null && ar.HeldGun != null && !switcher.IsThirdPerson == false) { var rg = ar.HeldGun.GetComponentInChildren<ZombieRush.Weapons.GunRig>(true); if (rg != null) gunBone = rg.GunBone; }
                    roots.Add((switcher.transform.position, switcher.transform.eulerAngles.y, bodyT.localEulerAngles.y, Time.deltaTime));
                    samples.Add((refT.InverseTransformPoint(gunBone.position), hand != null ? Vector3.Distance(hand.position, gunBone.position) : 0f, cam.transform.position));
                    if (headBone != null) heads.Add(switcher.transform.InverseTransformPoint(headBone.position));
                    if (headBone != null && switcher.IsThirdPerson) onScreen.Add(cam.transform.InverseTransformPoint(headBone.parent != null ? headBone.parent.position : headBone.position));
                    if (switcher.IsThirdPerson) camLocal.Add(cam.transform.localPosition);
                };
                // what the eye sees in third person: the upper body's place in the camera's view
                string OnScreenStats()
                {
                    if (onScreen.Count < 6) return "";
                    var s = onScreen.Skip(onScreen.Count / 5).ToList();
                    float j = 0f; for (int k = 2; k < s.Count; k++) j += (s[k] - 2f * s[k - 1] + s[k - 2]).magnitude * 1000f;
                    string r = $", body on screen: drift x {(s.Max(v => v.x) - s.Min(v => v.x)) * 1000:0} y {(s.Max(v => v.y) - s.Min(v => v.y)) * 1000:0} z {(s.Max(v => v.z) - s.Min(v => v.z)) * 1000:0} mm, shake {j / (s.Count - 2):0.0} mm/frame";
                    if (camLocal.Count > 6)
                    {
                        var c = camLocal.Skip(camLocal.Count / 5).ToList();
                        int jumps = 0; for (int k = 1; k < c.Count; k++) if ((c[k] - c[k - 1]).magnitude > 0.05f) jumps++;
                        r += $", camera boom z {c.Min(v => v.z):0.00} to {c.Max(v => v.z):0.00} m ({jumps} jumps over 5 cm; every 4th: {string.Join(" ", c.Where((v, i) => i % 4 == 0).Select(v => v.z.ToString("0.00")))})";
                    }
                    onScreen.Clear(); camLocal.Clear(); return r;
                }
                string Stats(string what)
                {
                    if (samples.Count < 5) return $"    {what}: {samples.Count} frames";
                    float acc = 0f, accMax = 0f, cacc = 0f;
                    for (int k = 2; k < samples.Count; k++)
                    {
                        float a2 = (samples[k].gunCam - 2f * samples[k - 1].gunCam + samples[k - 2].gunCam).magnitude * 1000f;
                        acc += a2; accMax = Mathf.Max(accMax, a2);
                        cacc += (samples[k].camWorld - 2f * samples[k - 1].camWorld + samples[k - 2].camWorld).magnitude * 1000f;
                    }
                    int n = samples.Count - 2;
                    float gmin = samples.Min(x => x.handGap), gmax = samples.Max(x => x.handGap);
                    var sw = samples.Skip(samples.Count / 5).ToList();   // after the first steps
                    string hsw = heads.Count > 10 ? $"head swing y {(heads.Skip(heads.Count / 5).Max(h => h.y) - heads.Skip(heads.Count / 5).Min(h => h.y)) * 1000:0} mm (head y every 4th frame, mm: {string.Join(" ", heads.Where((h, i) => i % 4 == 0).Select(h => (h.y * 1000).ToString("0")))}), " : "";
                    heads.Clear();
                    string swing = hsw + $"gun swing x {(sw.Max(x => x.gunCam.x) - sw.Min(x => x.gunCam.x)) * 1000:0} y {(sw.Max(x => x.gunCam.y) - sw.Min(x => x.gunCam.y)) * 1000:0} z {(sw.Max(x => x.gunCam.z) - sw.Min(x => x.gunCam.z)) * 1000:0} mm, ";
                    float racc = 0f, yawj = 0f, byj = 0f, dtMin = 1f, dtMax = 0f;
                    float vjh = 0f, vjv = 0f;
                    for (int k = 2; k < roots.Count; k++)
                    {
                        racc += (roots[k].pos - 2f * roots[k - 1].pos + roots[k - 2].pos).magnitude * 1000f;
                        // speed change per frame, frame time taken out (steady walking = 0)
                        Vector3 v1 = (roots[k - 1].pos - roots[k - 2].pos) / Mathf.Max(1e-4f, roots[k - 1].dt);
                        Vector3 v2 = (roots[k].pos - roots[k - 1].pos) / Mathf.Max(1e-4f, roots[k].dt);
                        Vector3 dv = v2 - v1;
                        vjv += Mathf.Abs(dv.y); dv.y = 0f; vjh += dv.magnitude;
                        yawj += Mathf.Abs(Mathf.DeltaAngle(roots[k - 1].yaw, roots[k].yaw) - Mathf.DeltaAngle(roots[k - 2].yaw, roots[k - 1].yaw));
                        byj += Mathf.Abs(Mathf.DeltaAngle(roots[k - 1].bodyYaw, roots[k].bodyYaw) - Mathf.DeltaAngle(roots[k - 2].bodyYaw, roots[k - 1].bodyYaw));
                        dtMin = Mathf.Min(dtMin, roots[k].dt); dtMax = Mathf.Max(dtMax, roots[k].dt);
                    }
                    int rn = Mathf.Max(1, roots.Count - 2);
                    roots.Clear();
                    string act = $"pose off {inactive}/{frames} frames, min hold {minW:0.00}, held {heldName}, ";
                    inactive = 0; frames = 0; minW = 1f;
                    return $"    {what}: {samples.Count} frames, {act}{swing}gun shake in view {acc / n:0.0} mm/frame (max {accMax:0.0}), camera shake {cacc / n:0.0} mm/frame, player root shake {racc / rn:0.0} mm/frame (speed change per frame: level {vjh / rn:0.00} m/s, up-down {vjv / rn:0.00} m/s), " +
                           $"player yaw jitter {yawj / rn:0.00} deg, body yaw jitter {byj / rn:0.00} deg, frame time {dtMin * 1000:0}-{dtMax * 1000:0} ms, hand-gun distance {gmin * 1000:0} to {gmax * 1000:0} mm" + OnScreenStats();
                }
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    var ph0 = switcher.GetComponent<PlayerHealth>(); if (ph0 != null) ph0.enabled = false;
                    RenderPipelineManager.beginCameraRendering += rec;
                }));
                foreach (var view in new[] { CharacterView.FirstPerson, CharacterView.ThirdPerson })
                {
                    var v = view;
                    for (int i = 0; i < weapons.weapons.Length; i++)
                    {
                        int idx = i;
                        string g = weapons.weapons[idx].name;
                        p.Add((0.2f, () => { switcher.SetView(v); weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); weapons.RefillAmmo(); }));
                        p.Add((1.0f, () =>
                        {
                            var aim = Object.FindAnyObjectByType<WeaponAimRig>();
                            var an = aim.GetComponent<Animator>();
                            hand = an.GetBoneTransform(HumanBodyBones.RightHand); headBone = an.GetBoneTransform(HumanBodyBones.Head);
                            Transform gunRoot = v == CharacterView.FirstPerson ? weapons.CurrentWeapon.GetComponent<ZombieRush.Weapons.WeaponViewModel>()?.model : aim.HeldGun;
                            var rig = gunRoot != null ? gunRoot.GetComponentInChildren<ZombieRush.Weapons.GunRig>(true) : null;
                            gunBone = rig != null ? rig.GunBone : null;
                            samples.Clear(); roots.Clear();
                        }));
                        p.Add((1.5f, () => { log.AppendLine($"  {v} {g}:"); log.AppendLine(Stats("standing")); samples.Clear(); ZombieRush.Core.GameInput.SetTouchMove(new Vector2(0f, 1f)); }));
                        p.Add((2.0f, () => { log.AppendLine(Stats("walking forward")); samples.Clear(); ZombieRush.Core.GameInput.SetTouchMove(new Vector2(1f, 0f)); }));
                        p.Add((1.5f, () => { log.AppendLine(Stats("strafing")); samples.Clear(); ZombieRush.Core.GameInput.SetTouchMove(new Vector2(0f, -1f)); }));
                        p.Add((1.5f, () => { log.AppendLine(Stats("walking back")); samples.Clear(); ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero); Shot(cam, $"Jit_{v}_{g}"); }));
                    }
                }
                p.Add((0.1f, () => { RenderPipelineManager.beginCameraRendering -= rec; ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero); }));
                return p;
            }

            if (mode.StartsWith("tpppitch"))
            {
                // Third person with the rifle, looking far up to far down: the camera boom (player view) and the
                // body bend seen from the side (the backpack must stay on the back, not sink into the body).
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    var ph0 = switcher.GetComponent<PlayerHealth>(); if (ph0 != null) ph0.enabled = false;
                    switcher.SetView(CharacterView.ThirdPerson);
                }));
                string pitchGun = mode.Contains(":") ? mode.Substring(mode.IndexOf(':') + 1) : "Rifle";
                int rifle = System.Array.FindIndex(weapons.weapons, w => w.name.Contains(pitchGun));
                p.Add((0.9f, () => { if (rifle >= 0) { weapons.Unlock(weapons.weapons[rifle].data); weapons.SelectWeapon(rifle); } }));
                // Top and bottom of the real look range from the view config, so a limit change is tested as it ships.
                float upMax = switcher.config != null ? switcher.config.pitchMax : 60f;
                float downMax = switcher.config != null ? -switcher.config.pitchMin : 55f;
                foreach (float pitch in new[] { -upMax, -30f, 0f, 30f, downMax })
                {
                    float pp = pitch;
                    string tag = pp < 0 ? $"Up{-pp:0}" : pp > 0 ? $"Down{pp:0}" : "Level";
                    p.Add((0.5f, () => { SetPitch(player, pp); weapons.RefillAmmo(); ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire); }));
                    p.Add((0.25f, () => { SetPitch(player, pp); ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire); }));
                    p.Add((0.3f, () => { ScreenCapture.CaptureScreenshot($"{Folder}/TPP_{pitchGun}_{tag}_Game.png"); UnityEditorInternal.InternalEditorUtility.RepaintAllViews(); }));
                    p.Add((0.2f, () =>
                    {
                        Side(switcher.transform, $"TPP_{pitchGun}_{tag}_Side", 60f);
                        var bgp = Object.FindAnyObjectByType<ZombieRush.Player.BodyGunPose>();
                        if (bgp != null) log.AppendLine($"  {pitchGun} {tag}: torso bend {bgp.DebugFix:0} deg (view pitch {bgp.DebugWantPitch:0}), steady move {bgp.DebugMove * 100f:0.0} cm, right hand from right shoulder (right, up, fwd) {bgp.DebugHandFromShoulder.x:0.00} {bgp.DebugHandFromShoulder.y:0.00} {bgp.DebugHandFromShoulder.z:0.00} m");
                    }));
                }
                p.Add((0.2f, () => SetPitch(player, 0f)));
                return p;
            }

            if (mode == "fppitch")
            {
                // First person, each gun, looking down, level and up: the gun must stay in the hands.
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    var ph0 = switcher.GetComponent<PlayerHealth>(); if (ph0 != null) ph0.enabled = false;
                    switcher.SetView(CharacterView.FirstPerson);
                }));
                for (int i = 0; i < weapons.weapons.Length; i++)
                {
                    int idx = i;
                    string g = weapons.weapons[idx].name;
                    p.Add((0.9f, () => { weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); weapons.RefillAmmo(); }));
                    foreach (float pitch in new[] { 40f, 0f, -35f })
                    {
                        float pp = pitch;
                        p.Add((0.6f, () => SetPitch(player, pp)));
                        p.Add((0.4f, () => Shot(cam, $"FPP_{g}_{(pp > 0 ? "Down" : pp < 0 ? "Up" : "Level")}")));
                    }
                }
                p.Add((0.1f, () => SetPitch(player, 0f)));
                return p;
            }

            if (mode == "gunhits")
            {
                // Does each gun hurt a zombie standing 6 m ahead? Three shots each, health logged, first and third person.
                GameObject z = null;
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    var ph0 = switcher.GetComponent<PlayerHealth>(); if (ph0 != null) ph0.enabled = false;
                }));
                foreach (var view in new[] { CharacterView.FirstPerson, CharacterView.ThirdPerson })
                {
                    var v = view;
                    p.Add((0.5f, () => switcher.SetView(v)));
                    for (int i = 0; i < weapons.weapons.Length; i++)
                    {
                        int idx = i;
                        string g = weapons.weapons[idx].name;
                        p.Add((0.8f, () =>
                        {
                            weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); weapons.RefillAmmo();
                            if (z != null) Object.Destroy(z);
                            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie_Wanderer.prefab");
                            Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                            z = Object.Instantiate(pf, switcher.transform.position + f * 6f, Quaternion.LookRotation(-f, Vector3.up));
                            var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                            var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.enabled = false;
                            // aim at its chest
                            var chest = z.transform.position + Vector3.up * 1.2f;
                            player.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(chest - player.transform.position, Vector3.up), Vector3.up);
                        }));
                        // steer until the camera's centre (the crosshair) is on the chest: in third person the camera sits off to the side
                        float pitchNow = 0f;
                        for (int it = 0; it < 4; it++)
                            p.Add((0.15f, () =>
                            {
                                var chest = z.transform.position + Vector3.up * 1.2f;
                                Vector3 want = (chest - cam.transform.position).normalized;
                                Vector3 have = cam.transform.forward;
                                float dyaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(have, Vector3.up), Vector3.ProjectOnPlane(want, Vector3.up), Vector3.up);
                                player.transform.rotation = Quaternion.Euler(0f, dyaw, 0f) * player.transform.rotation;
                                float dp = (Mathf.Asin(have.y) - Mathf.Asin(want.y)) * Mathf.Rad2Deg;
                                pitchNow += dp;
                                SetPitch(player, pitchNow);
                            }));
                        float before = 0f;
                        p.Add((0.3f, () => before = z.GetComponent<ZombieRush.Zombie.ZombieHealth>().CurrentHealth));
                        for (int k = 0; k < 3; k++)
                        {
                            p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire)));
                            int kk = k;
                            p.Add((0.03f, () => { ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire); if (kk == 0) Shot(cam, $"HitFlash_{v}_{g}"); }));
                            p.Add((0.45f, () => { }));
                        }
                        p.Add((0.1f, () =>
                        {
                            var h = z.GetComponent<ZombieRush.Zombie.ZombieHealth>();
                            var w = weapons.CurrentWeapon;
                            var ray = new Ray(cam.transform.position, cam.transform.forward);
                            string first = Physics.Raycast(ray, out var hh, 50f, w.hitMask, QueryTriggerInteraction.Ignore) ? $"{hh.collider.name} at {hh.distance:0.0} m" : "nothing";
                            log.AppendLine($"  {v} {g}: zombie health {before:0} -> {h.CurrentHealth:0}{(h.IsDead ? " (dead)" : "")}, magazine {w.CurrentMagazine}, camera ray hits {first}");
                            Shot(cam, $"Hit_{v}_{g}");
                        }));
                    }
                }
                p.Add((0.1f, () => { if (z != null) Object.Destroy(z); }));
                return p;
            }

            if (mode == "skinfx" || mode.StartsWith("skinfx "))
            {
                // Gun skins (ZombieRush.Cosmetics) on one gun ("skinfx" = pistol legendaries; "skinfx rifle" = every rifle
                // skin): for each, first then third person: the gun held (look, animated glow, gun particles); a legendary
                // skin also gets one shot (muzzle burst, tracer colour) and the zombie ahead killed as if by that gun (its
                // kill effect) at 0.15 / 0.5 / 1.1 / 2.6 s. Images Docs/Look/SkinFx_<gun>_<skin>_<view>_*.png
                // ("skinfx" alone: SkinFx_<skin>_<view>_*). The test's skin ownership is removed at the end.
                GameObject z = null;
                string gunKey = mode.Length > 7 ? mode.Substring(7).Trim().ToLowerInvariant() : "pistol";
                string[] skinIds = mode == "skinfx" ? new[] { "pistol.inferno", "pistol.voltage" }
                    : ZombieRush.Cosmetics.GunSkinCatalog.Current.ForWeapon(gunKey).Select(k => k.id).ToArray();
                int pistol = Mathf.Max(0, System.Array.FindIndex(weapons.weapons, w => w != null && w.name.IndexOf(gunKey, System.StringComparison.OrdinalIgnoreCase) >= 0));
                string prefix = mode == "skinfx" ? "" : gunKey + "_";
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    var ph0 = switcher.GetComponent<PlayerHealth>(); if (ph0 != null) ph0.enabled = false;
                }));
                foreach (var skinId in skinIds)
                    foreach (var view in new[] { CharacterView.FirstPerson, CharacterView.ThirdPerson })
                    {
                        string sid = skinId; var v = view;
                        string tag = $"{prefix}{sid.Substring(sid.IndexOf('.') + 1)}_{v}";
                        var skinAsset = ZombieRush.Cosmetics.GunSkinCatalog.Current.Find(sid);
                        bool legendary = skinAsset != null && skinAsset.HasFx;
                        p.Add((0.6f, () =>
                        {
                            ZombieRush.Cosmetics.GunSkins.Grant(sid);
                            ZombieRush.Cosmetics.GunSkins.Equip(gunKey, sid);
                            switcher.SetView(v);
                            weapons.Unlock(weapons.weapons[pistol].data); weapons.SelectWeapon(pistol); weapons.RefillAmmo();
                            if (z != null) Object.Destroy(z);
                            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie_Wanderer.prefab");
                            Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                            z = Object.Instantiate(pf, switcher.transform.position + f * 5f, Quaternion.LookRotation(-f, Vector3.up));
                            var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                            var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.enabled = false;
                            var chest = z.transform.position + Vector3.up * 1.2f;
                            player.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(chest - player.transform.position, Vector3.up), Vector3.up);
                        }));
                        float pitchNow = 0f;
                        for (int it = 0; it < 4; it++)
                            p.Add((0.15f, () =>
                            {
                                var chest = z.transform.position + Vector3.up * 1.2f;
                                Vector3 want = (chest - cam.transform.position).normalized, have = cam.transform.forward;
                                float dyaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(have, Vector3.up), Vector3.ProjectOnPlane(want, Vector3.up), Vector3.up);
                                player.transform.rotation = Quaternion.Euler(0f, dyaw, 0f) * player.transform.rotation;
                                pitchNow += (Mathf.Asin(have.y) - Mathf.Asin(want.y)) * Mathf.Rad2Deg;
                                SetPitch(player, pitchNow);
                            }));
                        p.Add((1.2f, () => Shot(cam, $"SkinFx_{tag}_Hold")));
                        if (!legendary) continue;
                        p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire)));
                        p.Add((0.03f, () => { ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire); Shot(cam, $"SkinFx_{tag}_Fire"); }));
                        p.Add((0.4f, () =>
                        {
                            var h = z.GetComponent<ZombieRush.Zombie.ZombieHealth>();
                            ZombieRush.Cosmetics.GunSkinFx.MarkHit(h, weapons.CurrentWeapon.data);
                            h.Kill(true);
                            var fxGo = z.GetComponentInChildren<ZombieRush.Cosmetics.SkinKillFx>(true);
                            var skin = ZombieRush.Cosmetics.GunSkins.EquippedSkin(gunKey);
                            var targets = Object.FindObjectsByType<ZombieRush.Cosmetics.GunSkinTarget>(FindObjectsInactive.Include);
                            int systems = 0; foreach (var t in targets) systems += t.GetComponentsInChildren<ParticleSystem>(true).Length;
                            log.AppendLine($"  {tag}: equipped {(skin != null ? skin.id : "none")}, fx {(skin != null && skin.HasFx)}, skin targets {targets.Length} " +
                                           $"(particle systems on them {systems}), zombie dead {h.IsDead}, kill effect {(fxGo != null ? fxGo.name : "NONE")}");
                        }));
                        p.Add((0.15f, () => Shot(cam, $"SkinFx_{tag}_Kill1")));
                        p.Add((0.35f, () => Shot(cam, $"SkinFx_{tag}_Kill2")));
                        p.Add((0.6f, () => Shot(cam, $"SkinFx_{tag}_Kill3")));
                        p.Add((1.5f, () => Shot(cam, $"SkinFx_{tag}_Kill4")));
                    }
                p.Add((0.1f, () =>
                {
                    if (z != null) Object.Destroy(z);
                    ZombieRush.Cosmetics.GunSkins.Equip(gunKey, "");
                    foreach (var sid in skinIds) PlayerPrefs.DeleteKey("zr.skins.owned." + sid);
                    PlayerPrefs.Save();
                }));
                return p;
            }

            if (mode == "intro" || mode == "introsquad" || mode == "introstart")
            {
                // The helicopter intro, played for real: the whole screen (letterbox and lines included) every 1.5 s
                // of intro time, as Docs/Look/Intro_NN.png, and what was where; then that play started cleanly.
                // "introstart": the opening fly-by only, every 0.25 s, to catch things popping in or out.
                bool start = mode == "introstart";
                float shotStep = start ? 0.25f : 1.5f, lastShot = start ? 7f : float.MaxValue;
                p.Clear();   // no moving the player first: the intro starts from the match's own start
                float nextShot = 0.5f; int shotNo = 0; bool ended = false;
                for (int k = 0; k < 1500; k++)
                {
                    p.Add((0.12f, () =>
                    {
                        if (ended) { extraWait = -0.12; return; }
                        var ic = ZombieRush.Effects.IntroCutscene.Current;
                        if (ic == null)
                        {
                            ended = true;
                            var gm = ZombieRush.Core.GameManager.Instance;
                            var table = Object.FindObjectsByType<ZombieRush.World.BasePickup>().Where(b => b.kind == ZombieRush.World.PickupKind.Weapon)
                                .OrderBy(b => (b.transform.position - switcher.transform.position).sqrMagnitude).FirstOrDefault();
                            log.AppendLine($"  intro over: game state {(gm != null ? gm.State.ToString() : "-")}, main camera on {(cam != null && cam.enabled)}, view {switcher.View}, " +
                                           $"player at {switcher.transform.position:F1}, nearest weapon table {(table != null ? Vector3.Distance(table.transform.position, switcher.transform.position).ToString("0.0") + " m" : "none")}, " +
                                           $"helicopter left {(GameObject.Find("IntroHelicopter") != null ? "YES" : "no")}, battle started {(ZombieRush.World.SafeBase.Instance != null && ZombieRush.World.SafeBase.Instance.BattleStarted)}");
                            Directory.CreateDirectory(Folder);
                            ScreenCapture.CaptureScreenshot($"{Folder}/Intro_After.png");
                            return;
                        }
                        if (ic.Clock < nextShot || ic.Clock > lastShot) return;
                        var heli = GameObject.Find("IntroHelicopter");
                        var icam = GameObject.Find("IntroCamera");
                        log.AppendLine($"  Intro_{shotNo:00} at {ic.Clock:0.0} s: helicopter {(heli != null && heli.activeInHierarchy ? heli.transform.position.ToString("F0") : "-")}, camera {(icam != null ? icam.transform.position.ToString("F0") : "-")}, player {switcher.transform.position:F1}");
                        Directory.CreateDirectory(Folder);
                        ScreenCapture.CaptureScreenshot($"{Folder}/Intro_{shotNo:00}.png");
                        shotNo++; nextShot += shotStep;
                    }));
                }
                return p;
            }

            if (mode == "horde")
            {
                // Do zombies come as a horde or as a single-file queue? Like a real wave: eight Wanderers climb out of
                // one spawn pad 30 m away in open ground, one every 0.7 s, and chase the player. Twice: first the old
                // way (ZombieAI.CrowdSpreading off, every zombie from the pad's exact spot), then the new one (spread
                // on, each from its own spot round the pad, like WaveManager.padScatter). Every 0.6 s after the last
                // one is out: how many walk right behind another (within 3 m, within 15 deg of the line to the
                // player = "in a queue"), and how wide the group is across the approach.
                var ph = switcher.GetComponent<PlayerHealth>();
                var group = new List<GameObject>();
                Vector3 pad = Vector3.zero, playerSpot = Vector3.zero; Quaternion playerFacing = Quaternion.identity;
                foreach (bool spread in new[] { false, true })
                {
                    bool on = spread;
                    string tag = on ? "Spread" : "Queue";
                    int inLine = 0, samples = 0; float widthSum = 0f, maxRise = -99f;
                    p.Add((0.6f, () =>
                    {
                        var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                        foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                        group.Clear();
                        maxRise = -99f;
                        ZombieRush.Zombie.ZombieAI.CrowdSpreading = on;
                        if (pad == Vector3.zero)
                        {
                            // open street, facing away from the base, the pad 30 m ahead on good spawn ground
                            MoveToOpenSpot(switcher.transform, true);
                            var sbase = ZombieRush.World.SafeBase.Instance;
                            if (sbase != null)
                            {
                                Vector3 away = switcher.transform.position - sbase.Center; away.y = 0f;
                                if (away.sqrMagnitude > 0.01f) switcher.transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
                            }
                            playerSpot = switcher.transform.position;
                            // the pad: the good spawn spot round the arena farthest from the player (the zone is small)
                            var zm = ZombieRush.World.ZoneManager.Instance;
                            float best = 0f;
                            if (zm != null)
                                for (int a = 0; a < 24; a++)
                                {
                                    Vector3 probe = zm.center + Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward * (zm.CurrentRadius * 0.8f);
                                    if (!ZombieRush.World.ArenaSpawn.TryNear(probe, zm.Shape, playerSpot, out var good, 4f, 8)) continue;
                                    float d = Vector3.Distance(good, playerSpot);
                                    if (d > best) { best = d; pad = good; }
                                }
                            if (best < 1f) pad = playerSpot + Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized * 25f;
                            Vector3 face = pad - playerSpot; face.y = 0f;
                            if (face.sqrMagnitude > 0.01f) switcher.transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
                            playerFacing = switcher.transform.rotation;
                            log.AppendLine($"  pad {Vector3.Distance(pad, playerSpot):0} m from the player");
                        }
                        else
                        {
                            var cc0 = switcher.GetComponent<CharacterController>(); if (cc0 != null) cc0.enabled = false;
                            switcher.transform.SetPositionAndRotation(playerSpot, playerFacing);
                            if (cc0 != null) cc0.enabled = true;
                        }
                        if (ph != null) ph.FullHeal();
                    }));
                    for (int k = 0; k < 8; k++)
                    {
                        p.Add((0.7f, () =>
                        {
                            Vector3 pos = pad;
                            if (on)
                            {
                                var zm = ZombieRush.World.ZoneManager.Instance;
                                Vector2 j = Random.insideUnitCircle * 3.5f;
                                if (zm != null && ZombieRush.World.ArenaSpawn.TryNear(pad + new Vector3(j.x, 0f, j.y), zm.Shape, playerSpot, out var s2)) pos = s2;
                            }
                            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie_Wanderer.prefab");
                            var z = Object.Instantiate(pf, pos, Quaternion.LookRotation(playerSpot - pos, Vector3.up));
                            var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                            var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.alwaysHunt = true;
                            group.Add(z);
                            if (ph != null) ph.FullHeal();
                        }));
                    }
                    for (int s = 0; s < 9; s++)
                    {
                        int step = s;
                        p.Add((0.6f, () =>
                        {
                            if (ph != null) ph.FullHeal();
                            Vector3 me = switcher.transform.position; me.y = 0f;
                            var far = new List<Vector3>();
                            foreach (var z in group) if (z != null) { var q = z.transform.position; q.y = 0f; if ((q - me).magnitude > 5f) far.Add(q); }
                            if (far.Count < 2) return;
                            Vector3 centre = Vector3.zero; foreach (var q in far) centre += q; centre /= far.Count;
                            Vector3 axis = (me - centre).normalized, side = Vector3.Cross(Vector3.up, axis);
                            float lo = float.MaxValue, hi = float.MinValue;
                            int lined = 0;
                            foreach (var a in far)
                            {
                                float x = Vector3.Dot(a - centre, side); lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x);
                                Vector3 toMe = (me - a).normalized;
                                foreach (var b in far)
                                {
                                    if (b == a) continue;
                                    Vector3 ab = b - a;
                                    if (ab.magnitude < 3f && Vector3.Dot(ab, toMe) > 0f && Vector3.Angle(ab, toMe) < 15f) { lined++; break; }   // someone right in front of it
                                }
                            }
                            inLine += lined; samples += far.Count; widthSum += hi - lo;
                            foreach (var z in group) if (z != null) maxRise = Mathf.Max(maxRise, z.transform.position.y - playerSpot.y);   // climbing onto anything?
                            if (step == 4)
                            {
                                // straight down over the zombie group itself, the floating SAFE ZONE sign hidden
                                var label = Object.FindAnyObjectByType<ZombieRush.UI.SafeZoneLabel>();
                                bool labelOn = label != null && label.gameObject.activeSelf;
                                if (labelOn) label.gameObject.SetActive(false);
                                var go = new GameObject("HordeCam");
                                var hc = go.AddComponent<Camera>(); hc.CopyFrom(cam); hc.fieldOfView = 60f;
                                go.transform.position = centre + Vector3.up * (playerSpot.y + 20f);
                                go.transform.rotation = Quaternion.LookRotation(Vector3.down, axis);
                                Shot(hc, $"Horde_{tag}");
                                Object.Destroy(go);
                                if (labelOn) label.gameObject.SetActive(true);
                            }
                        }));
                    }
                    p.Add((0.1f, () => log.AppendLine($"  {(on ? "WITH crowd spreading" : "OLD (no spreading)  ")}: {(samples > 0 ? 100f * inLine / samples : 0f):0}% of far zombies walking right behind another, group {(samples > 0 ? widthSum / 9f : 0f):0.0} m wide across the approach, highest zombie {maxRise:0.0} m above the player's ground")));
                }
                p.Add((0.1f, () => { ZombieRush.Zombie.ZombieAI.CrowdSpreading = true; foreach (var z in group) if (z != null) Object.Destroy(z); }));
                return p;
            }

            if (mode == "fencelook" || mode == "fencegates")
            {
                // The power fence. "fencelook": shots of a gate and the wall (Docs/Look/Fence_*.png). "fencegates": the gate
                // switch rules, logged: walking into a live gate zaps you back; the inside switch cuts it and it comes back
                // once you're through; left alone it comes back after switchOffSeconds; the outside switch works until the
                // gates seal, then not. Prompt shots with the HUD (Fence_Prompt_*.png).
                var sbase = ZombieRush.World.SafeBase.Instance;
                var ph = switcher.GetComponent<PlayerHealth>();
                var gate = ZombieRush.World.GateCurrent.All.Count > 0 ? ZombieRush.World.GateCurrent.All[0] : null;
                p.Clear();
                if (gate == null || sbase == null) { p.Add((0.5f, () => log.AppendLine("  FAILED: no gate current or safe base"))); return p; }
                var cfg = gate.config;
                Vector3 mid = (gate.lineA + gate.lineB) * 0.5f, outD = gate.outward;
                Vector3 alongD = (gate.lineB - gate.lineA); alongD.y = 0f; alongD.Normalize();
                ZombieRush.World.GateSwitch swIn = null, swOut = null;
                foreach (var sw in gate.GetComponentsInChildren<ZombieRush.World.GateSwitch>(true)) { if (sw.outsideSwitch) swOut = sw; else swIn = sw; }
                System.Func<float, Vector3> across = d => mid + outD * d;
                System.Action<Vector3> put = pos =>
                {
                    if (Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.down, out var g, 4f, ~0, QueryTriggerInteraction.Ignore)) pos = g.point;
                    var cc = switcher.GetComponent<CharacterController>();
                    cc.enabled = false; switcher.transform.position = pos + Vector3.up * 0.05f; cc.enabled = true;
                };
                System.Action<Vector3> face = at =>
                {
                    Vector3 d = at - switcher.transform.position; d.y = 0f;
                    if (d.sqrMagnitude > 1e-4f) switcher.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                };
                System.Func<float> side = () => Vector3.Dot(switcher.transform.position - mid, outD);
                var gates = ZombieRush.World.BaseGates.Instance;
                System.Action<string> st = tag => log.AppendLine($"  [{tag}] across={side():0.00} live={gate.Live} off={gate.SwitchedOff} left={gate.OffSecondsLeft:0.0} " +
                    $"phase={(gates != null ? gates.Phase.ToString() : "-")} near={(ZombieRush.World.GateSwitch.Near != null ? ZombieRush.World.GateSwitch.Near.name : "-")} " +
                    $"prompt='{(ZombieRush.World.GateSwitch.Near != null ? ZombieRush.World.GateSwitch.Near.PromptText(out _) : "")}'");
                System.Action<string> hud = n => { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Fence_{n}.png"); };
                Camera lc = null;
                System.Action<Vector3, Vector3, string> look = (from, at, name) =>
                {
                    if (lc == null) { lc = new GameObject("FenceLookCam").AddComponent<Camera>(); lc.CopyFrom(cam); lc.fieldOfView = 60f; lc.enabled = false; }
                    lc.transform.position = from; lc.transform.LookAt(at);
                    Shot(lc, "Fence_" + name);
                };
                p.Add((1.5f, () => { log.AppendLine($"  gate 0: {Vector3.Distance(gate.lineA, gate.lineB):0.0} m wide, switches in={swIn != null} out={swOut != null}"); put(across(-3f)); face(mid); st("inside, 3 m back"); }));
                if (mode == "fencelook")
                {
                    float gy = mid.y;
                    p.Add((1.0f, () => look(across(-5f) + Vector3.up * 1.7f, mid + Vector3.up * 1.2f, "GateInside")));
                    p.Add((0.3f, () => look(across(6f) + alongD * 2.5f + Vector3.up * 1.8f, mid + Vector3.up * 1.2f, "GateOutside")));
                    p.Add((0.3f, () => look(across(7f) - alongD * 6f + Vector3.up * 2.0f, mid - alongD * 25f + Vector3.up * 2.5f, "Wall")));
                    p.Add((0.3f, () => look(across(22f) + Vector3.up * 14f, sbase.Center + Vector3.up * 2f, "High")));
                    if (swIn != null) p.Add((0.3f, () => look(swIn.transform.position + swIn.front * 1.3f + Vector3.up * 0.25f, swIn.transform.position, "SwitchInside")));
                    if (swOut != null) p.Add((0.3f, () => look(swOut.transform.position + swOut.front * 1.3f + Vector3.up * 0.25f, swOut.transform.position, "SwitchOutside")));
                    p.Add((0.2f, () => { if (lc != null) Object.Destroy(lc.gameObject); }));
                    return p;
                }
                // walk into the live current from inside: expect zapped back inside
                p.Add((0.2f, () => { put(across(-0.2f)); st("stepped into the live current"); }));
                p.Add((0.5f, () => st("next frames (expect across < -0.9, live)")));
                // the inside switch: stand at it, look at it, prompt shot, throw it
                if (swIn != null)
                {
                    p.Add((0.8f, () => { put(swIn.transform.position + swIn.front * 1.0f); face(swIn.transform.position); st("at the inside switch"); }));
                    p.Add((0.3f, () => hud("Prompt_Inside")));
                    p.Add((0.6f, () => { gate.RequestOff(false); st("threw the inside switch"); }));
                    p.Add((0.6f, () => { st("after the switch (expect off)"); hud("Prompt_InsideOff"); }));
                    p.Add((0.3f, () => { put(across(-0.2f)); st("in the gate, current off (no zap)"); }));
                    p.Add((0.5f, () => { put(across(cfg.passThrough + 0.6f)); st("through to the outside"); }));
                    p.Add((0.8f, () => st("next frames (expect live again)")));
                    // left alone: back after switchOffSeconds
                    // (each step waits its own time after it runs)
                    p.Add((cfg.switchOffSeconds - 1.0f, () => { put(swIn.transform.position + swIn.front * 1.0f); gate.RequestOff(false); st("inside switch again, then wait"); }));
                    p.Add((1.5f, () => st($"{cfg.switchOffSeconds - 1f:0} s later (expect still off, sputtering)")));
                    p.Add((0.3f, () => st("past switchOffSeconds (expect live)")));
                }
                // no open window before wave 1: stepping out sealed the gates; the outside switch is refused until the wave
                // is cleared
                if (swOut != null)
                {
                    p.Add((0.5f, () => { put(swOut.transform.position + swOut.front * 1.1f); face(swOut.transform.position); st("outside after the first step out (expect sealed)"); }));
                    p.Add((0.5f, () => { gate.RequestOff(true); st("tried the outside switch in wave 1 (expect live, refused)"); }));
                    for (int i = 0; i < 12; i++)
                        p.Add((1.5f, () => { foreach (var z in ZombieRush.Zombie.ZombieHealth.Active.ToArray()) if (z != null && !z.IsDead) z.TakeDamage(100000f); }));
                    p.Add((1.0f, () => st("wave 1 cleared (expect open)")));
                }
                // the outside switch, while the gates are open: throw it, walk in
                if (swOut != null)
                {
                    p.Add((0.5f, () => { put(swOut.transform.position + swOut.front * 1.0f); face(swOut.transform.position); st("at the outside switch"); }));
                    p.Add((0.3f, () => hud("Prompt_Outside")));
                    p.Add((0.5f, () => { gate.RequestOff(true); st("threw the outside switch"); }));
                    p.Add((0.5f, () => { put(across(-(cfg.passThrough + 0.6f))); st("walked in"); }));
                    p.Add((0.8f, () => st("next frames (expect live again)")));
                    // wait for the seal with the player outside, then try the outside switch
                    p.Add((ZombieRush.World.BaseGates.Instance.config.openSeconds + 1f, () => { put(swOut.transform.position + swOut.front * 1.6f); st("outside, waiting for the seal"); }));
                    p.Add((0.5f, () => { put(swOut.transform.position + swOut.front * 1.1f); face(swOut.transform.position); st("after the seal, at the outside switch"); }));
                    p.Add((0.3f, () => hud("Prompt_OutsideSealed")));
                    p.Add((0.3f, () => { gate.RequestOff(true); st("tried the outside switch while sealed (expect live, refused)"); }));
                }
                return p;
            }

            if (mode == "looks")
            {
                // Every look in LookConfig from the same four spots (Docs/Look/Looks_<n>_<view>.png): first person
                // out over the arena, third person, the base from outside, and high over the arena. The look picked
                // before the test is put back at the end.
                int before = PlayerPrefs.GetInt("zr.look", 0);
                Vector3 spot = Vector3.zero; Quaternion facing = Quaternion.identity;
                p.Add((0.5f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    var sbase = ZombieRush.World.SafeBase.Instance;
                    if (sbase != null)
                    {
                        Vector3 away = switcher.transform.position - sbase.Center; away.y = 0f;
                        if (away.sqrMagnitude > 0.01f) switcher.transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
                    }
                    SetPitch(player, 2f);
                    spot = switcher.transform.position; facing = switcher.transform.rotation;
                    log.AppendLine($"  {ZombieRush.Effects.LookDirector.Count} looks; picked before the test: {before}");
                }));
                for (int i = 0; i < ZombieRush.Effects.LookDirector.Count; i++)
                {
                    int look = i;
                    string tag = $"Looks_{look}";
                    p.Add((0.8f, () =>
                    {
                        foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                        ZombieRush.Effects.LookDirector.Apply(look, false);
                        switcher.SetView(CharacterView.FirstPerson);
                        if (look == 0) log.AppendLine("  level: " + ZombieRush.Effects.LookDirector.Describe());
                        log.AppendLine($"  look {look}: {ZombieRush.Effects.LookDirector.NameOf(look)} (fog {RenderSettings.fogDensity:0.000}, ambient {RenderSettings.ambientSkyColor}, sun {(RenderSettings.sun != null ? RenderSettings.sun.intensity.ToString("0.00") : "-")})");
                    }));
                    p.Add((0.6f, () => { SetPitch(player, 2f); }));
                    p.Add((0.3f, () => Shot(cam, $"{tag}_FP")));
                    p.Add((0.8f, () => switcher.SetView(CharacterView.ThirdPerson)));
                    p.Add((0.5f, () => { SetPitch(player, 2f); }));
                    p.Add((0.3f, () => Shot(cam, $"{tag}_TP")));
                    p.Add((0.3f, () =>
                    {
                        switcher.SetView(CharacterView.FirstPerson);
                        var sbase = ZombieRush.World.SafeBase.Instance;
                        Vector3 c = sbase != null ? sbase.Center : spot;
                        Vector3 dir = spot - c; dir.y = 0f; dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
                        var go = new GameObject("LookCam");
                        var lc = go.AddComponent<Camera>(); lc.CopyFrom(cam); lc.fieldOfView = 60f;
                        // the base, from 30 m out at head height plus a little
                        go.transform.position = c + dir * 30f + Vector3.up * 4f;
                        go.transform.LookAt(c + Vector3.up * 4f);
                        Shot(lc, $"{tag}_Base");
                        // high over the arena, looking out to the zone edge (the floating SAFE ZONE sign hidden for this one)
                        var label = Object.FindAnyObjectByType<ZombieRush.UI.SafeZoneLabel>();
                        bool labelOn = label != null && label.gameObject.activeSelf;
                        if (labelOn) label.gameObject.SetActive(false);
                        go.transform.position = c + dir * 14f + Vector3.up * 24f;
                        go.transform.rotation = Quaternion.LookRotation(dir * 2.2f + Vector3.down, Vector3.up);
                        Shot(lc, $"{tag}_Wide");
                        if (labelOn) label.gameObject.SetActive(true);
                        Object.Destroy(go);
                    }));
                }
                p.Add((0.3f, () => { ZombieRush.Effects.LookDirector.Apply(before, false); log.AppendLine($"  put back look {before}"); }));
                return p;
            }

            if (mode == "feel")
            {
                // Game feel check: bullets at the ground in front (impacts, holes, tracers, kick), a hit from the
                // left (shake, arrow), and a faked last kill of a wave (slow motion). Logs what exists and when.
                var ph = switcher.GetComponent<PlayerHealth>();
                p.Add((0.5f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    switcher.SetView(CharacterView.FirstPerson);
                    SetPitch(player, 28f);   // looking down at the ground a few metres ahead
                    log.AppendLine($"  sounds made: tick {ZombieRush.Audio.ProceduralSfx.HitTick.length:0.000}s, headshot {ZombieRush.Audio.ProceduralSfx.Headshot.length:0.000}s, kill {ZombieRush.Audio.ProceduralSfx.KillThud.length:0.000}s");
                }));
                for (int i = 0; i < weapons.weapons.Length; i++)
                {
                    int idx = i;
                    string g = weapons.weapons[idx].name;
                    float fovBefore = 0f;
                    p.Add((0.8f, () => { weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); weapons.RefillAmmo(); }));
                    p.Add((0.02f, () => { fovBefore = cam.fieldOfView; ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire); }));
                    p.Add((0.03f, () =>
                    {
                        log.AppendLine($"  {g}: fov {fovBefore:0.0} -> {cam.fieldOfView:0.0} after the shot, shake on camera {(cam.GetComponent<ZombieRush.Core.CameraShake>() != null ? "yes" : "NO")}");
                    }));
                    p.Add((0.25f, () => { }));
                    p.Add((0.05f, () => { ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire); Shot(cam, $"Feel_{g}"); }));
                    p.Add((0.4f, () =>
                    {
                        int impacts = GameObject.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include).Count(ps => ps.name == "BulletImpact");
                        int holes = GameObject.FindObjectsByType<MeshRenderer>().Count(r => r.name == "BulletHole" && r.gameObject.activeInHierarchy);
                        int tracers = GameObject.FindObjectsByType<LineRenderer>(FindObjectsInactive.Include).Count(l => l.name == "Tracer");
                        log.AppendLine($"  {g}: impact bursts made {impacts}, bullet holes showing {holes}, tracer lines made {tracers}, magazine {weapons.CurrentWeapon.CurrentMagazine}");
                    }));
                }
                // close-up of the bullet holes: a temporary camera 0.7 m off the newest hole, looking straight at it
                p.Add((0.3f, () =>
                {
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    var hole = GameObject.FindObjectsByType<MeshRenderer>().FirstOrDefault(r => r.name == "BulletHole" && r.gameObject.activeInHierarchy);
                    if (hole == null) { log.AppendLine("  no bullet hole to look at"); return; }
                    var go = new GameObject("HoleCam");
                    var hc = go.AddComponent<Camera>();
                    hc.CopyFrom(cam); hc.fieldOfView = 40f; hc.nearClipPlane = 0.05f;
                    Vector3 n = -hole.transform.forward;   // the hole faces out along -forward
                    go.transform.position = hole.transform.position + n * 0.7f + Vector3.up * 0.05f;
                    go.transform.LookAt(hole.transform.position);
                    Shot(hc, "Feel_HoleCloseup");
                    Object.Destroy(go);
                    log.AppendLine($"  hole close-up taken at {hole.transform.position:F1}");
                }));
                // a zombie's hit from the player's left, outside the base
                p.Add((0.6f, () =>
                {
                    if (ph == null) return;
                    float before = ph.CurrentHealth;
                    ph.TakeDamage(15f, switcher.transform.position - switcher.transform.right * 2f);
                    var ind = Object.FindAnyObjectByType<ZombieRush.UI.DamageIndicatorUI>();
                    log.AppendLine($"  hit from the left: health {before:0} -> {ph.CurrentHealth:0}, damage arrows {(ind != null ? (ind.enabled ? "showing" : "made, idle") : "MISSING")}, protected {ph.Protected}");
                    // a second, heavier hit from behind on the right, then the whole game view with its UI
                    ph.TakeDamage(25f, switcher.transform.position - switcher.transform.forward * 2f + switcher.transform.right * 1.5f);
                    Directory.CreateDirectory(Folder);
                    ScreenCapture.CaptureScreenshot($"{Folder}/Feel_DamageArrows.png");
                }));
                // low health: colour drains, red vignette, muffled sound
                p.Add((1.6f, () =>
                {
                    if (ph == null) return;
                    ph.TakeDamage(ph.CurrentHealth - ph.maxHealth * 0.1f, switcher.transform.position + switcher.transform.forward * 2f);
                }));
                p.Add((0.3f, () =>
                {
                    var lp = Object.FindAnyObjectByType<AudioLowPassFilter>();
                    var vol = GameObject.Find("LowHealth")?.GetComponent<UnityEngine.Rendering.Volume>();
                    log.AppendLine($"  low health {ph.CurrentHealth:0}/{ph.maxHealth:0}: low-health look weight {(vol != null ? vol.weight.ToString("0.00") : "MISSING")}, sound cutoff {(lp != null && lp.enabled ? lp.cutoffFrequency.ToString("0") + " Hz" : "off")}");
                    ScreenCapture.CaptureScreenshot($"{Folder}/Feel_LowHealth.png");
                }));
                p.Add((0.2f, () => ph.FullHeal()));
                // a headshot kill and a second kill right after: the head comes off, DOUBLE KILL shows
                GameObject za = null, zb = null;
                p.Add((0.6f, () =>
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie_Wanderer.prefab");
                    Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                    za = Object.Instantiate(pf, switcher.transform.position + f * 5f + switcher.transform.right * 0.8f, Quaternion.LookRotation(-f, Vector3.up));
                    zb = Object.Instantiate(pf, switcher.transform.position + f * 6f - switcher.transform.right * 1.2f, Quaternion.LookRotation(-f, Vector3.up));
                    foreach (var z in new[] { za, zb })
                    {
                        var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                        var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.enabled = false;
                    }
                }));
                p.Add((0.12f, () =>
                {
                    var ha = za.GetComponent<ZombieRush.Zombie.ZombieHealth>();
                    Vector3 head = ha.HeadPosition - Vector3.up * 0.12f;
                    ha.TakeHit(1000f, true, head, (head - cam.transform.position).normalized, true);
                    var hb = zb.GetComponent<ZombieRush.Zombie.ZombieHealth>();
                    Vector3 chest = zb.transform.position + Vector3.up * 1.1f;
                    hb.TakeHit(150f, true, chest, (chest - cam.transform.position).normalized, false);
                }));
                p.Add((0.15f, () =>
                {
                    var streak = Object.FindAnyObjectByType<ZombieRush.UI.KillStreakUI>();
                    var an = za.GetComponentInChildren<Animator>();
                    var hbone = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
                    log.AppendLine($"  headshot kill: head scale {(hbone != null ? hbone.localScale.x.ToString("0.000") : "no bone")}; kill streak call-out {(streak != null && streak.enabled ? "showing" : "MISSING")}");
                    ScreenCapture.CaptureScreenshot($"{Folder}/Feel_Streak.png");
                }));
                p.Add((0.9f, () =>
                {
                    var an = za.GetComponentInChildren<Animator>();
                    var hbone = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
                    log.AppendLine($"  a moment later: head scale {(hbone != null ? hbone.localScale.x.ToString("0.000") : "no bone")}, the shotgun-strength kill slid {Vector3.Distance(zb.transform.position, switcher.transform.position):0.0} m from the player (was ~6.1)");
                    var go = new GameObject("CorpseCam");
                    var cc = go.AddComponent<Camera>();
                    cc.CopyFrom(cam); cc.fieldOfView = 45f;
                    go.transform.position = za.transform.position + switcher.transform.right * 1.8f + Vector3.up * 1.6f - Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized * 0.6f;
                    go.transform.LookAt(za.transform.position + Vector3.up * 0.6f);
                    Shot(cc, "Feel_HeadshotKill");
                    Object.Destroy(go);
                }));
                // the last kill of a wave (solo): a moment of slow motion
                p.Add((0.15f, () => { ZombieRush.Core.GameEvents.RaiseWaveStarted(99); ZombieRush.Core.GameEvents.RaiseZombiesRemainingChanged(0); }));
                p.Add((0.2f, () => log.AppendLine($"  last kill: time scale {Time.timeScale:0.00} (slow motion while < 1), frame {Time.frameCount}, real time {Time.unscaledTime:0.00}")));
                p.Add((1.2f, () => log.AppendLine($"  a second later: time scale {Time.timeScale:0.00}, fixed step {Time.fixedDeltaTime:0.000}, frame {Time.frameCount}, real time {Time.unscaledTime:0.00}")));
                p.Add((3f, () => log.AppendLine($"  3 s later: time scale {Time.timeScale:0.00}, fixed step {Time.fixedDeltaTime:0.000}, frame {Time.frameCount}, real time {Time.unscaledTime:0.00}")));
                return p;
            }

            if (mode == "headshots")
            {
                // Per gun, first person: one shot at a still Wanderer's head, then one at its chest, 6 m away.
                // Logs the damage, whether it counted as a headshot, and how many separate hits landed (a shotgun
                // blast must land as ONE hit per zombie, its pellets added up).
                GameObject z = null;
                int hitEvents = 0; float dealt = 0f;
                System.Action<ZombieRush.Zombie.ZombieHealth, float, bool> count = (zh, amount, byPlayer) => { if (byPlayer) { hitEvents++; dealt += amount; } };
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    var ph0 = switcher.GetComponent<PlayerHealth>(); if (ph0 != null) ph0.enabled = false;
                    ZombieRush.Zombie.ZombieHealth.AnyDamaged += count;
                    switcher.SetView(CharacterView.FirstPerson);
                    log.AppendLine($"  wave scaling: wave {ZombieRush.Core.WaveScaling.Wave}, gun damage x{ZombieRush.Core.WaveScaling.PlayerDamage:0.00}");
                }));
                for (int i = 0; i < weapons.weapons.Length; i++)
                {
                    int idx = i;
                    string g = weapons.weapons[idx].name;
                    foreach (bool aimHead in new[] { true, false })
                    {
                        bool head = aimHead;
                        Vector3 Target() => head
                            ? z.GetComponent<ZombieRush.Zombie.ZombieHealth>().HeadPosition - Vector3.up * 0.13f
                            : z.transform.position + Vector3.up * 1.1f;
                        p.Add((0.8f, () =>
                        {
                            weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); weapons.RefillAmmo();
                            if (z != null) Object.Destroy(z);
                            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie_Wanderer.prefab");
                            Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                            z = Object.Instantiate(pf, switcher.transform.position + f * 6f, Quaternion.LookRotation(-f, Vector3.up));
                            var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                            var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.enabled = false;
                        }));
                        float pitchNow = 0f;
                        for (int it = 0; it < 5; it++)
                            p.Add((0.15f, () =>
                            {
                                Vector3 want = (Target() - cam.transform.position).normalized;
                                Vector3 have = cam.transform.forward;
                                float dyaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(have, Vector3.up), Vector3.ProjectOnPlane(want, Vector3.up), Vector3.up);
                                player.transform.rotation = Quaternion.Euler(0f, dyaw, 0f) * player.transform.rotation;
                                pitchNow += (Mathf.Asin(have.y) - Mathf.Asin(want.y)) * Mathf.Rad2Deg;
                                SetPitch(player, pitchNow);
                            }));
                        float before = 0f; bool aimedHead = false;
                        p.Add((0.3f, () =>
                        {
                            var zh = z.GetComponent<ZombieRush.Zombie.ZombieHealth>();
                            before = zh.CurrentHealth; hitEvents = 0; dealt = 0f;
                            aimedHead = zh.IsHeadshot(cam.transform.position, cam.transform.forward);
                        }));
                        p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire)));
                        p.Add((0.03f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire)));
                        p.Add((0.5f, () =>
                        {
                            var zh = z.GetComponent<ZombieRush.Zombie.ZombieHealth>();
                            log.AppendLine($"  {g} at the {(head ? "HEAD " : "CHEST")}: crosshair on head {aimedHead}, hits {hitEvents}, damage {dealt:0} " +
                                           $"(health {before:0} -> {zh.CurrentHealth:0}{(zh.IsDead ? ", dead" : "")}), counted as headshot {zh.LastHitWasHeadshot}");
                            if (head) Shot(cam, $"Headshot_{g}");
                        }));
                    }
                }
                p.Add((0.1f, () => { if (z != null) Object.Destroy(z); ZombieRush.Zombie.ZombieHealth.AnyDamaged -= count; }));
                return p;
            }

            if (mode == "gatefire")
            {
                // 2026-11-16: the burning coal line across the main gate: the player walks over it; zombies chasing a
                // player inside the base stop outside it.
                var sbG = ZombieRush.World.SafeBase.Instance;
                var fire = GameObject.Find("GateFires") != null ? GameObject.Find("GateFires").transform.Cast<Transform>().OrderBy(t =>
                    sbG != null && sbG.playerStart != null ? Vector3.Angle(sbG.playerStart.forward, Vector3.ProjectOnPlane(t.position - sbG.Center, Vector3.up)) : 0f).FirstOrDefault() : null;
                var phG = switcher.GetComponent<PlayerHealth>();
                Vector3 outDir = Vector3.forward; Vector3 cG = Vector3.zero;
                void Put(float r, bool faceOut)
                {
                    var cc = switcher.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    var p2 = cG + outDir * r; p2.y = fire.position.y + 0.1f;
                    switcher.transform.SetPositionAndRotation(p2, Quaternion.LookRotation(faceOut ? outDir : -outDir));
                    if (cc != null) cc.enabled = true;
                }
                float Radius() => Vector3.ProjectOnPlane(switcher.transform.position - cG, Vector3.up).magnitude;
                void Pic(string n) { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/GateFire_{n}.png"); }
                var zs = new List<GameObject>();
                p.Add((0.8f, () =>
                {
                    if (fire == null || sbG == null) { log.AppendLine("  no GateFires / SafeBase"); return; }
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) { wm.StopAllCoroutines(); wm.enabled = false; }
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    if (phG != null) phG.enabled = false;
                    cG = sbG.Center; outDir = Vector3.ProjectOnPlane(fire.position - cG, Vector3.up).normalized;
                    log.AppendLine($"  gate fire {fire.name} at {Vector3.ProjectOnPlane(fire.position - cG, Vector3.up).magnitude:0.0} m, safe radius {sbG.radius:0.0}");
                    switcher.SetView(CharacterView.FirstPerson);
                    Put(21f, true);
                }));
                p.Add((0.02f, () => Pic("Inside")));
                // walk out over it (third person)
                p.Add((0.8f, () => { switcher.SetView(CharacterView.ThirdPerson); Put(22.5f, true); }));
                p.Add((1.3f, () => ZombieRush.Core.GameInput.SetTouchMove(new Vector2(0f, 0.6f))));
                p.Add((0.02f, () => { Pic("Crossing"); log.AppendLine($"  crossing: {Radius():0.0} m from centre"); }));
                p.Add((1.6f, () => { }));
                p.Add((0.02f, () => { ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero); log.AppendLine($"  walked out: {Radius():0.0} m from centre (fire line at {Vector3.ProjectOnPlane(fire.position - cG, Vector3.up).magnitude:0.0}) -> {(Radius() > sbG.radius + 0.5f ? "PASSED" : "STOPPED")}"); }));
                // back in, zombies come for the player
                p.Add((0.5f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson); Put(20f, true);
                    if (phG != null) { phG.enabled = true; phG.FullHeal(); }   // zombies only hunt players on the PlayerHealth list (inside the base nothing hurts)
                    var right = Vector3.Cross(Vector3.up, outDir);
                    var kinds = new[] { "Wanderer", "Runner", "Horror", "Wanderer", "Ghoul" };
                    for (int i = 0; i < kinds.Length; i++)
                    {
                        var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Zombie_{kinds[i]}.prefab");
                        if (pf == null) continue;
                        var pos = cG + outDir * (36f + i) + right * ((i - 2) * 2.5f);
                        if (Physics.Raycast(pos + Vector3.up * 20f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
                        var z = Object.Instantiate(pf, pos, Quaternion.LookRotation(-outDir));
                        var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                        zs.Add(z);
                    }
                    log.AppendLine($"  {zs.Count} zombies spawned 36-40 m out beyond the gate");
                }));
                p.Add((10f, () => { }));
                p.Add((0.02f, () =>
                {
                    Pic("Zombies_FP");
                    var rs = zs.Where(z => z != null).Select(z => Vector3.ProjectOnPlane(z.transform.position - cG, Vector3.up).magnitude).OrderBy(r => r).ToList();
                    log.AppendLine($"  zombies after 10 s: closest {(rs.Count > 0 ? rs[0] : 0f):0.0} m from centre (all: {string.Join(", ", rs.Select(r => r.ToString("0.0")))}), fire line at {Vector3.ProjectOnPlane(fire.position - cG, Vector3.up).magnitude:0.0}, safe radius {sbG.radius:0.0}");
                }));
                p.Add((0.6f, () => { switcher.SetView(CharacterView.ThirdPerson); Put(21f, true); }));
                p.Add((0.02f, () => Pic("Zombies_TP")));
                return p;
            }

            if (mode == "tpprobe")
            {
                // Third person standing with each gun: where the body's bones sit against the player, where the camera
                // is, what the body Animator plays, which way the held gun points.
                p.Add((0.6f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    MoveToOpenSpot(switcher.transform, true);
                    switcher.SetView(CharacterView.ThirdPerson);
                }));
                for (int i = 0; i < weapons.weapons.Length; i++)
                {
                    int idx = i;
                    p.Add((1.5f, () => { weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); }));
                    p.Add((0.1f, () =>
                    {
                        var pl = switcher.transform;
                        var ar = Object.FindAnyObjectByType<WeaponAimRig>();
                        var an = ar != null ? ar.GetComponent<Animator>() : null;
                        string B(HumanBodyBones b) { var t = an != null ? an.GetBoneTransform(b) : null; return t != null ? pl.InverseTransformPoint(t.position).ToString("F2") : "-"; }
                        var gp = Object.FindAnyObjectByType<BodyGunPose>();
                        var rig = ar != null && ar.HeldGun != null ? ar.HeldGun.GetComponentInChildren<ZombieRush.Weapons.GunRig>(true) : null;
                        var gb = rig != null ? rig.GunBone : null;
                        string gunDir = gb != null ? pl.InverseTransformDirection(gb.forward).ToString("F2") + " / up " + pl.InverseTransformDirection(gb.up).ToString("F2") : "-";
                        var st = an != null ? an.GetCurrentAnimatorStateInfo(0) : default;
                        var clips = an != null ? string.Join(",", an.GetCurrentAnimatorClipInfo(0).Select(c => $"{c.clip.name}:{c.weight:0.00}")) : "-";
                        log.AppendLine($"  {weapons.weapons[idx].name}: hips {B(HumanBodyBones.Hips)} head {B(HumanBodyBones.Head)} chest {B(HumanBodyBones.UpperChest)} rHand {B(HumanBodyBones.RightHand)} lHand {B(HumanBodyBones.LeftHand)}; " +
                                       $"camera {pl.InverseTransformPoint(cam.transform.position):F2} pitch {cam.transform.eulerAngles.x:0}; gun bone fwd {gunDir}; " +
                                       $"gunpose active {(gp != null && gp.Active)} handsFromBody {(gp != null && gp.HandsFromBody)} fix {(gp != null ? gp.DebugFix : 0f):0} wantPitch {(gp != null ? gp.DebugWantPitch : 0f):0} gunPitch {(gp != null ? gp.DebugGunPitch : 0f):0}; " +
                                       $"aiming {(ar != null && ar.Aiming)} holdW {(ar != null ? ar.HoldWeight : 0f):0.00}; anim ctrl {(an != null && an.runtimeAnimatorController != null ? an.runtimeAnimatorController.name : "-")} clips {clips} avatar {(an != null && an.avatar != null ? an.avatar.name + (an.avatar.isValid ? "" : " INVALID") + (an.avatar.isHuman ? " human" : " generic") : "-")}; " +
                                       $"animator enabled {(an != null && an.enabled)} init {(an != null && an.isInitialized)} bound playables {(an != null && an.hasBoundPlayables)} state hash {st.shortNameHash} len {st.length:0.00} layers {(an != null ? an.layerCount : 0)} " +
                                       $"params {(an != null ? string.Join(",", an.parameters.Select(q => q.name + "=" + (q.type == AnimatorControllerParameterType.Float ? an.GetFloat(q.name).ToString("0.0") : q.type == AnimatorControllerParameterType.Bool ? an.GetBool(q.name).ToString() : "-"))) : "-")}; " +
                                       $"animators on player {string.Join(",", pl.GetComponentsInChildren<Animator>(true).Select(x => x.name + (x.enabled ? "" : "(off)") + ":" + (x.runtimeAnimatorController != null ? x.runtimeAnimatorController.name : "none")))}; " +
                                       $"runtime clips {(an != null && an.runtimeAnimatorController != null ? string.Join(",", an.runtimeAnimatorController.animationClips.Select(c => c == null ? "NULL" : c.name + "/" + c.length.ToString("0.00"))) : "-")}; " +
                                       $"graph {(an != null && an.playableGraph.IsValid() ? an.playableGraph.GetEditorName() + " outputs " + an.playableGraph.GetOutputCount() : "none")}");
                        if (an != null) { an.Rebind(); an.Update(0f); log.AppendLine($"    after Rebind: clips {string.Join(",", an.GetCurrentAnimatorClipInfo(0).Select(c => c.clip.name))}, hips {B(HumanBodyBones.Hips)}"); }
                        Directory.CreateDirectory(Folder);
                        ScreenCapture.CaptureScreenshot($"{Folder}/TpProbe_{weapons.weapons[idx].name}.png");
                    }));
                }
                return p;
            }

            if (mode == "akhold")
            {
                // 2026-11-16: the AK held still (after it has settled) and during a quick look turn: how much the gun
                // moves in view and how far each hand slides on it, first and third person.
                int rifleI = System.Array.FindIndex(weapons.weapons, w => w != null && w.data != null && w.data.hasScope);
                var rows = new List<(Vector3 gun, Vector3 lh, Vector3 rh, float gunYaw)>();
                bool rec = false; float turn = 0f;
                Transform gunB = null, lH = null, rH = null; Transform refT = null;
                System.Action<ScriptableRenderContext, Camera> sample = (ctx, c) =>
                {
                    if (c != cam) return;
                    if (turn > 0f) switcher.transform.Rotate(0f, 90f * Time.deltaTime, 0f);   // the look turn, like the mouse
                    if (!rec || gunB == null || refT == null) return;
                    var gl = gunB.InverseTransformPoint(lH != null ? lH.position : gunB.position);
                    var gr = gunB.InverseTransformPoint(rH != null ? rH.position : gunB.position);
                    Vector3 f = refT.InverseTransformDirection(gunB.forward);
                    rows.Add((refT.InverseTransformPoint(gunB.position), gl, gr, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg));
                };
                void Find(bool fp)
                {
                    gunB = lH = rH = null;
                    var w = weapons.CurrentWeapon;
                    if (fp)
                    {
                        refT = cam.transform;
                        var vm = w.GetComponent<ZombieRush.Weapons.WeaponViewModel>();
                        var rig = vm != null && vm.model != null ? vm.model.GetComponentInChildren<ZombieRush.Weapons.GunRig>(true) : null;
                        gunB = rig != null ? rig.GunBone : null;
                        var arms = cam.transform.GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name.StartsWith("FirstPersonArms_") && t.gameObject.activeInHierarchy);
                        if (arms != null) foreach (var t in arms.GetComponentsInChildren<Transform>()) { if (t.name == "LeftHand") lH = t; if (t.name == "RightHand") rH = t; }
                    }
                    else
                    {
                        refT = switcher.transform;
                        var ar = Object.FindAnyObjectByType<WeaponAimRig>();
                        var rig = ar != null && ar.HeldGun != null ? ar.HeldGun.GetComponentInChildren<ZombieRush.Weapons.GunRig>(true) : null;
                        gunB = rig != null ? rig.GunBone : null;
                        var an = ar != null ? ar.GetComponent<Animator>() : null;
                        if (an != null) { lH = an.GetBoneTransform(HumanBodyBones.LeftHand); rH = an.GetBoneTransform(HumanBodyBones.RightHand); }
                    }
                    log.AppendLine($"    found gun bone {(gunB != null ? gunB.name : "NONE")}, left hand {(lH != null)}, right hand {(rH != null)}");
                }
                string Range(string what)
                {
                    if (rows.Count < 5) return $"    {what}: {rows.Count} frames";
                    string R(System.Func<(Vector3 gun, Vector3 lh, Vector3 rh, float gunYaw), Vector3> sel)
                    {
                        var v = rows.Select(sel).ToList();
                        return $"x {(v.Max(a => a.x) - v.Min(a => a.x)) * 1000:0} y {(v.Max(a => a.y) - v.Min(a => a.y)) * 1000:0} z {(v.Max(a => a.z) - v.Min(a => a.z)) * 1000:0}";
                    }
                    float jit = 0f; for (int k = 2; k < rows.Count; k++) jit += (rows[k].gun - 2f * rows[k - 1].gun + rows[k - 2].gun).magnitude * 1000f;
                    var s = $"    {what}: {rows.Count} frames, gun moves {R(r => r.gun)} mm (shake {jit / (rows.Count - 2):0.00} mm/frame), gun turns {rows.Max(r => r.gunYaw) - rows.Min(r => r.gunYaw):0.0} deg, LEFT hand slides on gun {R(r => r.lh)} mm, RIGHT hand slides {R(r => r.rh)} mm";
                    rows.Clear(); return s;
                }
                p.Add((0.6f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    MoveToOpenSpot(switcher.transform, true);
                    RenderPipelineManager.beginCameraRendering += sample;
                }));
                foreach (var view in new[] { CharacterView.FirstPerson, CharacterView.ThirdPerson })
                {
                    bool fp = view == CharacterView.FirstPerson;
                    string v = fp ? "FP" : "TP";
                    p.Add((2.5f, () => { switcher.SetView(view); weapons.Unlock(weapons.weapons[rifleI].data); weapons.SelectWeapon(rifleI); log.AppendLine($"  {v} AK:"); }));
                    p.Add((3.0f, () => { Find(fp); rec = true; }));
                    p.Add((0.02f, () => { rec = false; log.AppendLine(Range("standing still 3 s")); }));
                    p.Add((1.0f, () => { rec = true; turn = 1f; }));
                    p.Add((0.02f, () => { rec = false; turn = 0f; log.AppendLine(Range("turning 90 deg/s")); }));
                    p.Add((0.6f, () => { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/AkHold_{v}.png"); }));
                }
                p.Add((0.1f, () => RenderPipelineManager.beginCameraRendering -= sample));
                return p;
            }

            if (mode == "hudui")
            {
                // 2026-11-17: simple side-feed messages, the phone HUD editor (Pause > CUSTOMIZE HUD) and the
                // mobile performance trims (forced on in the editor for this run).
                void HShot(string n) { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Hud_{n}.png"); }
                var fi = typeof(ZombieRush.UI.HudEditor).GetField("instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                System.Func<ZombieRush.UI.HudEditor> ed = () => fi.GetValue(null) as ZombieRush.UI.HudEditor;
                System.Action<string, object[]> call = (m, a) => typeof(ZombieRush.UI.HudEditor).GetMethod(m, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).Invoke(ed(), a);
                PointerEventData Pe(Vector2 at) => new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = at };
                p.Add((1.0f, () =>
                {
                    MoveToOpenSpot(switcher.transform, true);
                    ZombieRush.Core.GameSettings.ControlsOverride = ZombieRush.Core.ControlScheme.Touch;
                    ZombieRush.Core.MobilePerformance.ForceInEditor = true;
                    log.AppendLine("  " + ZombieRush.Core.MobilePerformance.Apply());
                }));
                p.Add((1.0f, () =>
                {
                    var lc = Object.FindAnyObjectByType<ZombieRush.Core.MobileLightCuller>();
                    log.AppendLine($"  light culler: {(lc != null ? lc.LitCount : -1)} of {(lc != null ? lc.Managed : -1)} scene lights on");
                    ZombieRush.Core.GameEvents.RaiseWaveAnnounced(3);
                    ZombieRush.Core.GameEvents.RaiseNotice("SAFE BASE", "GEAR UP  ·  STEP OUT TO FIGHT");
                    ZombieRush.UI.PickupToast.Show("+12 RIFLE AMMO");
                    ZombieRush.Core.GameEvents.RaiseWaveCompleted(2, 8f);
                }));
                p.Add((0.6f, () => HShot("Feed")));
                p.Add((0.5f, () => { planPaused = true; if (ZombieRush.Core.GameManager.Instance.State == ZombieRush.Core.GameState.Playing) ZombieRush.Core.GameManager.Instance.TogglePause(); }));
                p.Add((0.8f, () =>
                {
                    HShot("Pause");
                    var feed = GameObject.Find("SideFeed");
                    log.AppendLine($"  paused: state {ZombieRush.Core.GameManager.Instance.State}, timeScale {Time.timeScale}, feed lines active {(feed != null && feed.transform.Find("Lines") != null ? feed.transform.Find("Lines").gameObject.activeSelf.ToString() : "no feed")}, feed thinks playing {typeof(ZombieRush.UI.PickupToast).GetField("gamePlaying", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null)}, feeds {Object.FindObjectsByType<ZombieRush.UI.PickupToast>().Length}, pause panel active {Object.FindAnyObjectByType<ZombieRush.UI.PauseMenuUI>(FindObjectsInactive.Include)?.panel?.gameObject.activeInHierarchy}");
                }));
                p.Add((0.3f, () =>
                {
                    var pm = Object.FindAnyObjectByType<ZombieRush.UI.PauseMenuUI>();
                    typeof(ZombieRush.UI.PauseMenuUI).GetMethod("OpenHudEditor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(pm, null);
                }));
                p.Add((0.6f, () => HShot("Editor")));
                p.Add((0.3f, () =>
                {
                    // drag FIRE 300 px left and 150 px up; make JUMP bigger
                    var tc = ZombieRush.UI.TouchControlsUI.Instance;
                    var fire = tc.Controls.Find(c => c.key == "Fire");
                    var c0 = new Vector3[4]; fire.rt.GetWorldCorners(c0);
                    Vector2 mid = RectTransformUtility.WorldToScreenPoint(null, (c0[0] + c0[2]) * 0.5f);
                    call("OnPointerDown", new object[] { Pe(mid) });
                    call("OnDrag", new object[] { Pe(mid + new Vector2(-300f, 150f)) });
                    call("OnPointerUp", new object[] { Pe(mid + new Vector2(-300f, 150f)) });
                    var jump = tc.Controls.Find(c => c.key == "Jump");
                    jump.rt.GetWorldCorners(c0);
                    call("OnPointerDown", new object[] { Pe(RectTransformUtility.WorldToScreenPoint(null, (c0[0] + c0[2]) * 0.5f)) });
                    call("OnPointerUp", new object[] { Pe(Vector2.zero) });
                    call("Resize", new object[] { 0.3f });
                    log.AppendLine($"  edit: fire {fire.homePos} -> {fire.pos}, jump size {jump.size:0.00}");
                }));
                p.Add((0.5f, () => HShot("Edited")));
                p.Add((0.2f, () =>
                {
                    call("Close", new object[] { true });
                    planPaused = false;
                    log.AppendLine($"  saved: fire '{PlayerPrefs.GetString("zr.hud.Fire", "")}', jump '{PlayerPrefs.GetString("zr.hud.Jump", "")}', editor open {ZombieRush.UI.HudEditor.IsOpen}");
                    ZombieRush.Core.GameManager.Instance.Resume();
                }));
                p.Add((0.8f, () => HShot("AfterEdit")));
                p.Add((0.3f, () =>
                {
                    // leave the editor's layout as it was
                    var tc = ZombieRush.UI.TouchControlsUI.Instance; tc.ResetAll(); tc.Save();
                    ZombieRush.Core.GameSettings.ControlsOverride = null;
                    ZombieRush.Core.MobilePerformance.ForceInEditor = false;
                }));
                return p;
            }

            if (mode == "touchui")
            {
                // 2026-11-17: the phone's on-screen controls (user: "buttons too large"), shown in the Game view
                p.Add((1.0f, () => { MoveToOpenSpot(switcher.transform, true); ZombieRush.Core.GameSettings.ControlsOverride = ZombieRush.Core.ControlScheme.Touch; }));
                p.Add((0.1f, () =>
                {
                    Directory.CreateDirectory(Folder);
                    ScreenCapture.CaptureScreenshot($"{Folder}/TouchUI.png");
                    log.AppendLine($"  screen {Screen.width}x{Screen.height}");
                    foreach (var t in Object.FindObjectsByType<ZombieRush.UI.TouchControlsUI>(FindObjectsInactive.Include))
                        log.AppendLine($"  TouchControlsUI on '{t.name}' active {t.isActiveAndEnabled} scale {t.buttonScale} root '{(t.controlsRoot != null ? t.controlsRoot.name : "null")}' fire scale {(t.controlsRoot != null && t.controlsRoot.transform.Find("Fire") != null ? t.controlsRoot.transform.Find("Fire").localScale.x : -1f)}");
                    foreach (var b in Object.FindObjectsByType<ZombieRush.UI.TouchButton>())
                    {
                        var rt = (RectTransform)b.transform; var c = new Vector3[4]; rt.GetWorldCorners(c);
                        var canvas = rt.GetComponentInParent<Canvas>().rootCanvas;
                        Camera uc = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                        Vector2 a = RectTransformUtility.WorldToScreenPoint(uc, c[0]), z = RectTransformUtility.WorldToScreenPoint(uc, c[2]);
                        log.AppendLine($"  {b.name}: {(z.y - a.y) / Screen.height * 100f:0}% of screen height, centre at ({(a.x + z.x) * 0.5f / Screen.width * 100f:0}%, {(a.y + z.y) * 0.5f / Screen.height * 100f:0}%)");
                    }
                }));
                p.Add((0.5f, () => ZombieRush.Core.GameSettings.ControlsOverride = null));
                return p;
            }

            if (mode == "duck")
            {
                // 2026-11-16: crouching ducks the giant (Horror) zombie's swing (ZombieConfig highSwing);
                // and no turret can be put down inside the safe base.
                var ph = switcher.GetComponent<PlayerHealth>();
                GameObject z = null;
                float hp0 = 0f, lastHp = 0f;
                p.Add((0.6f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var zz in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(zz.gameObject);
                    MoveToOpenSpot(switcher.transform, true);
                    switcher.SetView(CharacterView.ThirdPerson);
                }));
                foreach (bool crouch in new[] { false, true })
                {
                    string tag = crouch ? "crouched" : "standing";
                    p.Add((0.8f, () =>
                    {
                        if (ZombieRush.Core.GameInput.TouchCrouchActive != crouch) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Crouch);
                        ph.Revive();
                        hp0 = ph.CurrentHealth + ph.CurrentArmor; lastHp = hp0;
                        var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie_Horror.prefab");
                        Vector3 f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                        z = Object.Instantiate(pf, switcher.transform.position + f * 3f, Quaternion.LookRotation(-f, Vector3.up));
                        var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                        var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.alwaysHunt = true;
                    }));
                    for (int k = 0; k < 17; k++)
                    {
                        int kk = k;
                        p.Add((0.3f, () =>
                        {
                            float hpNow = ph.CurrentHealth + ph.CurrentArmor;
                            if (hpNow < lastHp - 0.5f)
                            {
                                var near = Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()
                                    .Where(q => !q.IsDead && Vector3.Distance(q.transform.position, switcher.transform.position) < 4.5f)
                                    .Select(q => $"{q.name} {Vector3.Distance(q.transform.position, switcher.transform.position):0.0}m");
                                log.AppendLine($"    {tag} hit -{lastHp - hpNow:0} at step {kk}, crouching {switcher.GetComponent<PlayerController>().IsCrouching}, near: {string.Join(", ", near)}");
                            }
                            lastHp = hpNow;
                            if (kk == 12) { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Duck_{tag}.png"); }
                        }));
                    }
                    p.Add((0.5f, () =>
                    {
                        var cc = switcher.GetComponent<CharacterController>();
                        log.AppendLine($"  {tag}: capsule height {(cc != null ? cc.height : -1f):0.00}, crouching {switcher.GetComponent<PlayerController>().IsCrouching}, 5 s next to a giant: health+armour lost {hp0 - (ph.CurrentHealth + ph.CurrentArmor):0}");
                        if (z != null) Object.Destroy(z);
                        foreach (var t in Object.FindObjectsByType<ZombieRush.Zombie.ToxicZone>()) Object.Destroy(t.gameObject);
                    }));
                }
                p.Add((0.3f, () => { if (ZombieRush.Core.GameInput.TouchCrouchActive) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Crouch); }));
                // turret: inside the base (centre, by a gate) and outside
                foreach (var (where, r) in new[] { ("base centre", 0f), ("in a gate", 26f), ("outside", 34f) })
                {
                    p.Add((0.6f, () =>
                    {
                        var sb = ZombieRush.World.SafeBase.Instance;
                        var cc = switcher.GetComponent<CharacterController>();
                        if (cc != null) cc.enabled = false;
                        switcher.transform.SetPositionAndRotation(sb.Center + Quaternion.Euler(0f, 14.5f, 0f) * Vector3.forward * r + Vector3.up * 0.2f,
                            Quaternion.Euler(0f, 14.5f, 0f));
                        if (cc != null) cc.enabled = true;
                    }));
                    p.Add((0.5f, () =>
                    {
                        var dep = ZombieRush.Weapons.TurretDeployer.Local;
                        int before = Object.FindObjectsByType<ZombieRush.Weapons.Turret>().Length;
                        string got = "";
                        System.Action<string, string> on = (a, b) => got = a;
                        ZombieRush.Core.GameEvents.OnNotice += on;
                        try
                        {
                            if (dep != null)
                            {
                                var f = typeof(ZombieRush.Weapons.TurretDeployer).GetField("readyAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                f?.SetValue(dep, 0f);
                                dep.Use();
                            }
                        }
                        finally { ZombieRush.Core.GameEvents.OnNotice -= on; }
                        int after = Object.FindObjectsByType<ZombieRush.Weapons.Turret>().Length;
                        log.AppendLine($"  turret {where} ({r:0} m, base radius {ZombieRush.World.SafeBase.Instance.radius:0.0}): owned {dep?.Owned}, turrets {before} -> {after}, notice '{got}'");
                    }));
                }
                return p;
            }

            if (mode == "irons")
            {
                // 2026-11-16: iron-sight aim (pistol, shotgun): right click raises the gun to the eye, sights on the
                // middle of the screen; from first and third person; hip, aimed, and just after a shot while aimed.
                p.Add((0.6f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    MoveToOpenSpot(switcher.transform, true);
                }));
                void IShot(string name)
                {
                    Directory.CreateDirectory(Folder);
                    ScreenCapture.CaptureScreenshot($"{Folder}/Irons_{name}.png");
                    log.AppendLine($"  {name}: fov {cam.fieldOfView:0.0}, vmZoom {switcher.ViewmodelZoom:0.00}, aim {switcher.AimAmount:0.00}, scoped {switcher.Scoped}, atEye {switcher.ScopedAtEye}, throughScope {switcher.ThroughScope}");
                }
                foreach (var style in new[] { ZombieRush.Weapons.GunStyle.Pistol, ZombieRush.Weapons.GunStyle.Shotgun })
                {
                    int gi = System.Array.FindIndex(weapons.weapons, w => w != null && w.data != null && w.data.ironSights && (w.Style == ZombieRush.Weapons.GunStyle.Shotgun) == (style == ZombieRush.Weapons.GunStyle.Shotgun));
                    if (gi < 0) continue;
                    foreach (var view in new[] { CharacterView.FirstPerson, CharacterView.ThirdPerson })
                    {
                        string v = (view == CharacterView.FirstPerson ? "FP_" : "TP_") + style;
                        p.Add((0.5f, () => switcher.SetView(view)));
                        p.Add((1.0f, () => { weapons.Unlock(weapons.weapons[gi].data); weapons.SelectWeapon(gi); weapons.RefillAmmo(); }));
                        p.Add((0.02f, () => IShot($"{v}_Hip")));
                        p.Add((0.8f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim)));
                        p.Add((0.02f, () => IShot($"{v}_Aimed")));
                        p.Add((0.06f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire)));
                        p.Add((0.02f, () => IShot($"{v}_AimedShot")));
                        p.Add((0.6f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire)));
                        p.Add((0.02f, () => IShot($"{v}_AimedSettled")));
                        p.Add((0.6f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim)));   // aim off
                    }
                }
                return p;
            }

            if (mode == "scope")
            {
                // 2026-11-16: the realistic scope (gun showing below the sight), the view kick, and no firing in the base.
                var pc = switcher.GetComponent<PlayerController>();
                p.Add((0.3f, () =>
                {
                    var sb0 = ZombieRush.World.SafeBase.Instance;
                    var pos = startSpawn;
                    log.AppendLine($"  start: game put the player at {pos:F1} facing {startSpawnYaw:0}, PlayerStart {(sb0 != null && sb0.playerStart != null ? sb0.playerStart.position.ToString("F1") : "none")}, {(sb0 != null ? Vector3.ProjectOnPlane(pos - sb0.Center, Vector3.up).magnitude : -1f):0.0} m from base centre, safe radius {(sb0 != null ? sb0.radius : 0f):0.0}");
                    // back to that spot, first person, for a look
                    switcher.SetView(CharacterView.FirstPerson);
                    var cc0 = switcher.GetComponent<CharacterController>();
                    if (cc0 != null) cc0.enabled = false;
                    switcher.transform.SetPositionAndRotation(startSpawn, Quaternion.Euler(0f, startSpawnYaw, 0f));
                    if (cc0 != null) cc0.enabled = true;
                }));
                p.Add((0.3f, () => { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Scope_Start.png"); }));
                p.Add((0.6f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    MoveToOpenSpot(switcher.transform, true);
                }));
                void Shot(string name, string note)
                {
                    Directory.CreateDirectory(Folder);
                    ScreenCapture.CaptureScreenshot($"{Folder}/Scope_{name}.png");
                    float kick = pc != null && pc.cameraPivot != null ? Mathf.DeltaAngle(pc.cameraPivot.localEulerAngles.x, pc.Pitch) : 0f;
                    var w = weapons.CurrentWeapon;
                    log.AppendLine($"  {name}: {note}; view kick {kick:0.00} deg up, mag {(w != null ? w.CurrentMagazine : -1)}, fov {cam.fieldOfView:0.0}, vmZoom {switcher.ViewmodelZoom:0.00}, scoped {switcher.Scoped}, atEye {switcher.ScopedAtEye}");
                }
                int rifle = System.Array.FindIndex(weapons.weapons, w => w != null && w.data != null && w.data.hasScope);
                int shotgun = System.Array.FindIndex(weapons.weapons, w => w != null && w.Style == ZombieRush.Weapons.GunStyle.Shotgun);
                foreach (var view in new[] { CharacterView.FirstPerson, CharacterView.ThirdPerson })
                {
                    string v = view == CharacterView.FirstPerson ? "FP" : "TP";
                    p.Add((0.5f, () => switcher.SetView(view)));
                    if (rifle >= 0)
                    {
                        // each step: the action, then the wait
                        p.Add((0.9f, () => { weapons.Unlock(weapons.weapons[rifle].data); weapons.SelectWeapon(rifle); weapons.RefillAmmo(); }));
                        p.Add((0.7f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim)));
                        p.Add((0.02f, () => Shot($"{v}_Rifle_Scoped", "scoped, still")));
                        p.Add((0.3f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire)));
                        p.Add((0.02f, () => Shot($"{v}_Rifle_ScopedBurst", "scoped, 0.3 s into a burst")));
                        p.Add((0.6f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire)));
                        p.Add((0.02f, () => Shot($"{v}_Rifle_ScopedSettled", "scoped, 0.6 s after the burst")));
                        p.Add((0.5f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim)));   // aim off
                        p.Add((0.25f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire)));
                        p.Add((0.02f, () => Shot($"{v}_Rifle_HipBurst", "hip, 0.25 s into a burst")));
                        p.Add((0.3f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire)));
                    }
                    if (shotgun >= 0)
                    {
                        p.Add((0.9f, () => { weapons.Unlock(weapons.weapons[shotgun].data); weapons.SelectWeapon(shotgun); weapons.RefillAmmo(); }));
                        p.Add((0.07f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire)));
                        p.Add((0.02f, () => Shot($"{v}_Shotgun_Kick", "hip, 0.07 s after the shot")));
                        p.Add((0.8f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire)));
                        p.Add((0.02f, () => Shot($"{v}_Shotgun_Settled", "0.8 s after")));
                    }
                }
                // no firing inside the safe base
                p.Add((0.8f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var sb = ZombieRush.World.SafeBase.Instance;
                    if (sb == null) { log.AppendLine("  base: no SafeBase"); return; }
                    var cc = switcher.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    switcher.transform.position = sb.Center + Vector3.up * 0.3f;
                    if (cc != null) cc.enabled = true;
                    weapons.SelectWeapon(0); weapons.RefillAmmo();
                }));
                int magBefore = 0;
                p.Add((0.6f, () =>
                {
                    var sb = ZombieRush.World.SafeBase.Instance;
                    magBefore = weapons.CurrentWeapon.CurrentMagazine;
                    log.AppendLine($"  base: ring active {(sb != null && sb.ring != null && sb.ring.gameObject.activeInHierarchy)}, inside {(sb != null && sb.Contains(switcher.transform.position))}, gun {weapons.CurrentWeapon.name}, mag before {magBefore}");
                    ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire);
                }));
                p.Add((0.02f, () => { Shot("Base_NoFire", "inside the base, trigger held 0.6 s"); log.AppendLine($"  base: shots fired {magBefore - weapons.CurrentWeapon.CurrentMagazine}"); }));
                p.Add((0.1f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire)));
                // at the wall: just inside it, and standing in a gate opening (both inside the base: no firing);
                // then one step outside (firing again). Facing out, a shot of the wall.
                foreach (var (tag, r, ang) in new[] { ("WallInside", 24.6f, 60f), ("Gate", 25.9f, 14.5f), ("Outside", 28.5f, 14.5f) })
                {
                    p.Add((0.5f, () =>
                    {
                        var sb2 = ZombieRush.World.SafeBase.Instance;
                        var dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                        var at = sb2.Center + dir * r;
                        var cc = switcher.GetComponent<CharacterController>();
                        if (cc != null) cc.enabled = false;
                        switcher.transform.SetPositionAndRotation(at + Vector3.up * 0.1f, Quaternion.LookRotation(tag == "WallInside" ? dir : -dir));
                        if (cc != null) cc.enabled = true;
                        weapons.RefillAmmo();
                    }));
                    p.Add((0.6f, () => { magBefore = weapons.CurrentWeapon.CurrentMagazine; ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire); }));
                    p.Add((0.02f, () => { Shot($"Edge_{tag}", "trigger held 0.6 s"); log.AppendLine($"  {tag}: {Vector3.ProjectOnPlane(switcher.transform.position - ZombieRush.World.SafeBase.Instance.Center, Vector3.up).magnitude:0.0} m from centre, inside base {ZombieRush.World.SafeBase.Instance.Contains(switcher.transform.position)}, shots fired {magBefore - weapons.CurrentWeapon.CurrentMagazine}"); }));
                    p.Add((0.3f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire)));
                }
                return p;
            }

            if (mode == "pacing")
            {
                // Wave pacing as played: the player outside the base, unhurt; a zombie that comes within KillRange
                // dies after a short reaction delay (a decent shooter). Logs, per wave: seconds from the announce to
                // the first zombie up and to the first one within reach, the longest stretch with no zombie within
                // SightRange while the wave ran, and the wave's length. The player's saved profile, best wave and
                // hint counters are put back afterwards (kills during the test would add to them).
                const float KillRange = 10f, SightRange = 30f, Reaction = 1.0f, RunFor = 180f;
                var saved = new Dictionary<string, object>();
                string[] intKeys = { "zr.profile.xp", "zr.profile.kills", "zr.profile.waves", "zr.profile.highScore", "zr.profile.turrets", "zr.profile.rewardLevel", "zr.bestWave", "zr.wallet.coins", "zr.wallet.gems",
                                     "zr.hint.crateIntro", "zr.hint.crateAfford", "zr.hint.workbench", "zr.hint.crateDone", "zr.hint.workbenchDone" };
                float t0 = 0f, waveAt = 0f, firstUp = -1f, firstNear = -1f, lastSeen = 0f, longestGap = 0f;
                int wave = 0; bool running = false;
                var seenSince = new Dictionary<ZombieRush.Zombie.ZombieHealth, float>();
                System.Action<int> onAnnounce = w => { log.AppendLine($"  [announce {w} at {Time.time:0.0}]"); wave = w; waveAt = Time.time; firstUp = firstNear = -1f; lastSeen = Time.time; longestGap = 0f; running = true; };
                System.Action<int, float> onDone = (w, b) =>
                {
                    running = false;
                    log.AppendLine($"  wave {w}: first zombie up {(firstUp < 0 ? -1 : firstUp - waveAt):0.0} s, first within {KillRange} m {(firstNear < 0 ? -1 : firstNear - waveAt):0.0} s, longest stretch with none within {SightRange} m {longestGap:0.0} s, wave took {Time.time - waveAt:0.0} s");
                };
                bool tickFailed = false;
                EditorApplication.CallbackFunction tick = () =>
                {
                  try
                  {
                    if (!EditorApplication.isPlaying) return;
                    // the player stays a target (zombies hunt PlayerHealth.All) but never goes down
                    var phh = PlayerHealth.Instance; if (phh != null && !phh.IsDead) phh.FullHeal();
                    if (!running)
                    {
                        // a wave that began before the test was listening (the player was outside early): track it now
                        var wmn = ZombieRush.Waves.WaveManager.Instance;
                        if (wmn == null || wmn.CurrentWave <= wave || wmn.AliveCount + wmn.RemainingInWave <= 0) return;
                        onAnnounce(wmn.CurrentWave);
                    }
                    var me = switcher.transform.position;
                    bool any = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>())
                    {
                        if (z == null || z.IsDead) continue;
                        if (firstUp < 0f) firstUp = Time.time;
                        float d = Vector3.Distance(z.transform.position, me);
                        if (d <= SightRange) any = true;
                        if (d <= KillRange)
                        {
                            if (firstNear < 0f) firstNear = Time.time;
                            if (!seenSince.ContainsKey(z)) seenSince[z] = Time.time;
                            else if (Time.time - seenSince[z] >= Reaction) z.TakeHit(99999f, true, z.transform.position + Vector3.up, Vector3.forward);
                        }
                    }
                    if (any) lastSeen = Time.time;
                    else longestGap = Mathf.Max(longestGap, Time.time - lastSeen);
                  }
                  catch (System.Exception e) { if (!tickFailed) { tickFailed = true; log.AppendLine("  [tick error] " + e.Message); } }
                };
                p.Add((0.6f, () =>
                {
                    foreach (var k in intKeys) if (PlayerPrefs.HasKey(k)) saved[k] = PlayerPrefs.GetInt(k);
                    saved["zr.profile.weapons"] = PlayerPrefs.GetString("zr.profile.weapons", "");
                    foreach (var w in ((string)saved["zr.profile.weapons"]).Split('|')) if (w.Length > 0 && PlayerPrefs.HasKey("zr.profile.wk." + w)) saved["zr.profile.wk." + w] = PlayerPrefs.GetInt("zr.profile.wk." + w);
                    switcher.SetView(CharacterView.FirstPerson);
                }));
                p.Add((25.0f, () =>
                {
                    ZombieRush.Core.GameEvents.OnWaveAnnounced += onAnnounce;
                    ZombieRush.Core.GameEvents.OnWaveCompleted += onDone;
                    // out of the base (the fight starts once someone steps out): the nearest walkable open spot outside it
                    var sbase = ZombieRush.World.SafeBase.Instance;
                    Vector3 spot = switcher.transform.position;
                    bool found = false;
                    for (float r = 20f; r <= 80f && !found; r += 4f)
                        for (int a = 0; a < 24 && !found; a++)
                        {
                            Vector3 c = sbase.Center + Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward * r;
                            if (!UnityEngine.AI.NavMesh.SamplePosition(c, out var nh, 3f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                            if (sbase.Contains(nh.position, 6f)) continue;
                            if (Physics.CheckSphere(nh.position + Vector3.up * 1.2f, 1f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            spot = nh.position; found = true;
                        }
                    var pcc = switcher.GetComponent<CharacterController>();
                    if (pcc != null) pcc.enabled = false;
                    switcher.transform.position = spot + Vector3.up * 0.05f;
                    if (pcc != null) pcc.enabled = true;
                    EditorApplication.update += tick;
                    // a wave that already began before the test was listening counts from now
                    var wmNow = ZombieRush.Waves.WaveManager.Instance;
                    if (wmNow != null && wmNow.CurrentWave > 0 && wmNow.AliveCount + wmNow.RemainingInWave > 0) onAnnounce(wmNow.CurrentWave);
                    t0 = Time.time;
                    log.AppendLine($"  outside at {switcher.transform.position:F1} (found {found}, inside base {sbase.Contains(switcher.transform.position)})");
                }));
                p.Add((RunFor, () => { }));
                p.Add((0.1f, () =>
                {
                    EditorApplication.update -= tick;
                    ZombieRush.Core.GameEvents.OnWaveAnnounced -= onAnnounce;
                    ZombieRush.Core.GameEvents.OnWaveCompleted -= onDone;
                    log.AppendLine($"  [end: wave {ZombieRush.Waves.WaveManager.Instance?.CurrentWave}, running {running}, alive {ZombieRush.Waves.WaveManager.Instance?.AliveCount}]");
                    if (running) log.AppendLine($"  wave {wave} still running after {Time.time - waveAt:0.0} s: first up {(firstUp < 0 ? -1 : firstUp - waveAt):0.0} s, longest gap {longestGap:0.0} s, alive {ZombieRush.Waves.WaveManager.Instance?.AliveCount}, left {ZombieRush.Waves.WaveManager.Instance?.RemainingInWave}");
                    // the player's own saved state back
                    foreach (var k in intKeys) { if (saved.TryGetValue(k, out var v)) PlayerPrefs.SetInt(k, (int)v); else PlayerPrefs.DeleteKey(k); }
                    foreach (var kv in saved) if (kv.Key.StartsWith("zr.profile.wk.")) PlayerPrefs.SetInt(kv.Key, (int)kv.Value);
                    PlayerPrefs.SetString("zr.profile.weapons", (string)saved["zr.profile.weapons"]);
                    PlayerPrefs.Save();
                    log.AppendLine("  profile restored");
                }));
                return p;
            }

            if (mode == "reload")
            {
                // The pistol reload at the same moments twice: the hip straightening off (the hand pack's own hold,
                // as before) and on. The motion must be the same; only the whole hold is turned a little.
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    MoveToOpenSpot(switcher.transform, true);
                }));
                p.Add((25.0f, () => { }));
                var pd = weapons.weapons[0].data;
                float keep = pd.hipStraighten;
                foreach (float straight in new[] { 0f, keep })
                {
                    float s = straight;
                    p.Add((0.5f, () => { pd.hipStraighten = s; weapons.SelectWeapon(0); weapons.RefillAmmo(); }));
                    p.Add((1.0f, () => { var w = weapons.CurrentWeapon; for (int k = 0; k < 3; k++) w.TryUse(); }));
                    p.Add((0.6f, () => weapons.CurrentWeapon.TryReload()));
                    foreach (float at in new[] { 0.25f, 0.6f, 1.0f })
                    {
                        float a = at;
                        p.Add((at == 0.25f ? 0.25f : at == 0.6f ? 0.35f : 0.4f, () => { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Reload_{(s > 0f ? "On" : "Off")}_{a:0.00}.png"); }));
                    }
                    p.Add((1.5f, () => { }));
                }
                p.Add((0.1f, () => pd.hipStraighten = keep));
                return p;
            }

            if (mode == "racks")
            {
                // The base wall racks and wave unlocks: in front of the AK rack before anything opens (locked, taking
                // it refused), then wave 2 cleared (the AK opens: notice and arrow), then the player steps up to it
                // and takes it. The weapon panel's squares show in every shot.
                var rackT = GameObject.Find("PlayerBase/WallRacks/Rack_Rifle");
                var rackGun = weapons.weapons.FirstOrDefault(w => w != null && w.data != null && w.data.name == "Weapon_Rifle");
                void Stand(float dist)
                {
                    if (rackT == null) return;
                    var cc = switcher.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    Vector3 at = rackT.transform.position - Vector3.up * 0.45f + rackT.transform.forward * dist;
                    switcher.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-rackT.transform.forward));
                    if (cc != null) cc.enabled = true;
                }
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                }));
                p.Add((25.0f, () => Stand(2.6f)));   // past the loading screen
                p.Add((1.0f, () =>
                {
                    log.AppendLine($"  start: rack {(rackT != null)}, AK open {ZombieRush.Core.WaveUnlocks.IsOpen(rackGun != null ? rackGun.data : null)}, grenades open {ZombieRush.Core.WaveUnlocks.GrenadesOpen}");
                    Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Racks_Locked.png");
                }));
                p.Add((0.3f, () => Stand(0.6f)));
                p.Add((1.0f, () => log.AppendLine($"  at the locked rack: AK carried {weapons.IsUnlocked(rackGun.data)} (must be False)")));
                p.Add((0.2f, () => { Stand(2.6f); ZombieRush.Core.GameEvents.RaiseWaveCompleted(1, 20f); ZombieRush.Core.GameEvents.RaiseWaveCompleted(2, 20f); }));
                p.Add((1.0f, () =>
                {
                    log.AppendLine($"  wave 2 cleared: AK open {ZombieRush.Core.WaveUnlocks.IsOpen(rackGun.data)}, grenades open {ZombieRush.Core.WaveUnlocks.GrenadesOpen}");
                    Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Racks_Open.png");
                }));
                p.Add((0.3f, () => Stand(0.6f)));
                p.Add((1.2f, () => log.AppendLine($"  at the open rack: AK carried {weapons.IsUnlocked(rackGun.data)} (must be True), in hand {weapons.CurrentWeapon.name}")));
                p.Add((0.6f, () => { Stand(2.6f); Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Racks_Taken.png"); }));
                return p;
            }

            if (mode == "notices")
            {
                // The top-centre notice feed (sample lines, Game view) and the recoil climb: a rifle burst from a
                // standing aim, the look pitch before, at the end and 1 s after (the kept share must stay).
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    MoveToOpenSpot(switcher.transform, true);
                }));
                p.Add((25.0f, () => { }));   // past the loading screen
                p.Add((0.1f, () =>
                {
                    ZombieRush.UI.PickupToast.Show("+12 RIFLE AMMO");
                    ZombieRush.UI.PickupToast.Notice("SAFE BASE", "STEP OUT TO FIGHT. GATES OPEN BETWEEN WAVES", new Color(0.3f, 0.8f, 0.4f));
                    ZombieRush.UI.PickupToast.Show("NO FIRING IN THE SAFE BASE", new Color(1f, 0.45f, 0.35f));
                    // two kill feed lines (straight into the feed: a real kill event would add to the player's profile)
                    var feed = Object.FindAnyObjectByType<ZombieRush.UI.KillFeedUI>();
                    var add = typeof(ZombieRush.UI.KillFeedUI).GetMethod("Add", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (feed != null && add != null) { add.Invoke(feed, new object[] { "You [Pistol] Runner" }); add.Invoke(feed, new object[] { "You [Pistol] Wanderer (headshot)" }); }
                }));
                p.Add((0.8f, () => { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Notices.png"); }));
                var pcr = switcher.GetComponent<PlayerController>();
                float pitch0 = 0f, yaw0 = 0f;
                int ri = Mathf.Max(0, System.Array.FindIndex(weapons.weapons, w => w != null && w.data != null && w.data.name.Contains("Rifle")));
                p.Add((0.3f, () => { weapons.Unlock(weapons.weapons[ri].data); weapons.SelectWeapon(ri); weapons.RefillAmmo(); }));
                p.Add((1.0f, () => { pitch0 = pcr.Pitch; yaw0 = switcher.transform.eulerAngles.y; ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire); }));
                p.Add((1.0f, () =>
                {
                    ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire);
                    log.AppendLine($"  burst 1 s: aim climbed {pitch0 - pcr.Pitch:0.00} deg, turned {Mathf.DeltaAngle(yaw0, switcher.transform.eulerAngles.y):0.00} deg, mag {weapons.CurrentWeapon.CurrentMagazine}");
                }));
                p.Add((1.0f, () => log.AppendLine($"  1 s later: aim still {pitch0 - pcr.Pitch:0.00} deg above the start (kept share {weapons.CurrentWeapon.data.recoilKeep:0.00})")));
                // hints: scrap for an upgrade, then a wave ends: the workbench line and the arrow on the workbench;
                // a level-up line. The hint counters are cleared before and after (the player's own state).
                p.Add((0.2f, () =>
                {
                    ZombieRush.UI.FeatureHints.ResetAll();
                    var cur = ZombieRush.Player.PlayerCurrency.Instance; if (cur != null) cur.AddCoins(2000);
                    ZombieRush.Core.GameEvents.RaiseWaveCompleted(1, 20f);
                    var lvl = typeof(ZombieRush.UI.FeatureHints).GetMethod("HandleLevelUp", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                    lvl?.Invoke(null, new object[] { 4 });
                    switcher.transform.rotation = Quaternion.LookRotation(-switcher.transform.forward);   // the base behind: the arrow on the screen edge
                }));
                p.Add((0.8f, () =>
                {
                    Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Hints.png");
                    log.AppendLine($"  hints: workbench affordable {ZombieRush.UI.WorkbenchUI.AnyAffordable()}, workbench in scene {Object.FindAnyObjectByType<ZombieRush.World.Workbench>() != null}");
                }));
                p.Add((0.2f, () => ZombieRush.UI.FeatureHints.ResetAll()));
                // workbench upgrades on the gun in hand: two damage levels and one magazine level; the weapon plate's
                // upgrade line must show them
                p.Add((0.3f, () =>
                {
                    var up = ZombieRush.Player.WeaponUpgrades.Local;
                    var gun = weapons.CurrentWeapon.data;
                    var cur = ZombieRush.Player.PlayerCurrency.Instance; if (cur != null) cur.AddCoins(2000);
                    bool a = up != null && up.TryBuy(gun, ZombieRush.Data.UpgradeStat.Damage);
                    bool b = up != null && up.TryBuy(gun, ZombieRush.Data.UpgradeStat.Damage);
                    bool c = up != null && up.TryBuy(gun, ZombieRush.Data.UpgradeStat.Magazine);
                    log.AppendLine($"  bought on {gun.weaponName}: damage {a}/{b}, magazine {c}; magazine now {weapons.CurrentWeapon.MagazineSize}");
                }));
                p.Add((0.5f, () => { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Upgrades_Plate.png"); }));
                return p;
            }

            if (mode == "bench")
            {
                // The workbench: scrap for upgrades and the rifle carried; the HUD "UPGRADE READY" badge and notice
                // (Bench_Hud), the panel on the pistol (Bench_Panel), after buying two damage levels and a magazine
                // level (Bench_Bought), then the rifle's page (Bench_Rifle). Docs/Look/Bench_*.png.
                var rifle = weapons.weapons.Select(w => w != null ? w.data : null).FirstOrDefault(d => d != null && d.weaponName == "Rifle");
                p.Add((4.0f, () =>
                {
                    if (rifle != null) weapons.Unlock(rifle);
                    var cur = ZombieRush.Player.PlayerCurrency.Instance; if (cur != null) cur.AddCoins(420);
                }));
                p.Add((1.2f, () => { Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Bench_Hud.png");
                                     log.AppendLine($"  affordable {ZombieRush.UI.WorkbenchUI.AnyAffordable()}, scrap {ZombieRush.Player.PlayerCurrency.Instance?.Coins}"); }));
                p.Add((0.8f, () => ZombieRush.UI.WorkbenchUI.Open()));
                p.Add((0.8f, () => { ScreenCapture.CaptureScreenshot($"{Folder}/Bench_Panel.png"); log.AppendLine($"  panel open {ZombieRush.UI.WorkbenchUI.IsOpen}"); }));
                p.Add((0.3f, () =>
                {
                    var ui = Object.FindAnyObjectByType<ZombieRush.UI.WorkbenchUI>();
                    ui.Buy(ZombieRush.Data.UpgradeStat.Damage); ui.Buy(ZombieRush.Data.UpgradeStat.Damage); ui.Buy(ZombieRush.Data.UpgradeStat.Magazine);
                    var up = ZombieRush.Player.WeaponUpgrades.Local;
                    log.AppendLine($"  bought on {ui.Gun.weaponName}: damage {up.Level(ui.Gun, ZombieRush.Data.UpgradeStat.Damage)}, magazine {up.Level(ui.Gun, ZombieRush.Data.UpgradeStat.Magazine)}, scrap left {ZombieRush.Player.PlayerCurrency.Instance?.Coins}");
                }));
                p.Add((0.8f, () => ScreenCapture.CaptureScreenshot($"{Folder}/Bench_Bought.png")));
                p.Add((0.3f, () => { var ui = Object.FindAnyObjectByType<ZombieRush.UI.WorkbenchUI>(); ui.nextGun.onClick.Invoke(); log.AppendLine($"  next gun: {ui.Gun.weaponName}"); }));
                p.Add((0.8f, () => ScreenCapture.CaptureScreenshot($"{Folder}/Bench_Rifle.png")));
                p.Add((0.3f, () => ZombieRush.Core.GameInput.CloseMenu()));
                return p;
            }

            if (mode == "fpaim")
            {
                // First person, each gun at the hip and aimed (Game view): where the muzzle and the gun land on screen,
                // the aim zoom and the scope state, so a bad aimed view can be measured.
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    MoveToOpenSpot(switcher.transform, true);
                }));
                p.Add((25.0f, () => { }));   // past the loading screen
                void AimLog(string name)
                {
                    var w = weapons.CurrentWeapon;
                    var vm = w != null ? w.GetComponent<ZombieRush.Weapons.WeaponViewModel>() : null;
                    string where = "no muzzle";
                    if (vm != null && vm.muzzle != null)
                    {
                        Vector3 c = cam.transform.InverseTransformPoint(vm.muzzle.position);
                        where = $"muzzle cam {c.ToString("F3")} ({Mathf.Atan2(c.x, c.z) * Mathf.Rad2Deg:0.0} deg right, {Mathf.Atan2(c.y, c.z) * Mathf.Rad2Deg:0.0} deg up)";
                    }
                    var d = w != null ? w.data : null;
                    log.AppendLine($"  {name}: state {(ZombieRush.Core.GameManager.Instance != null ? ZombieRush.Core.GameManager.Instance.State.ToString() : "-")}, reloading {(w != null && w.IsReloading)}, mag {(w != null ? w.CurrentMagazine : -1)}, aimHeld {ZombieRush.Core.GameInput.AimHeld}, " +
                                   $"aim {switcher.AimAmount:0.00}, scoped {switcher.Scoped}, atEye {switcher.ScopedAtEye}, zoom {switcher.ViewmodelZoom:0.00}, fov {cam.fieldOfView:0.0}, {where}" +
                                   (d != null ? $"; data aimsAtEye {d.AimsAtEye} hasScope {d.hasScope} ironSights {d.ironSights} sightHeight {d.sightHeight:0.000} sightForward {d.sightForward:0.000} scopeEyeHeight {d.scopeEyeHeight:0.000} aimZoom {d.aimZoom:0.00}" : ""));
                    Directory.CreateDirectory(Folder);
                    ScreenCapture.CaptureScreenshot($"{Folder}/FPAim_{name}.png");
                }
                for (int i = 0; i < weapons.weapons.Length; i++)
                {
                    int idx = i;
                    string g = weapons.weapons[idx].name;
                    p.Add((0.05f, () => { if (switcher.AimAmount > 0.5f) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim); }));
                    p.Add((1.2f, () => { weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); weapons.RefillAmmo(); }));
                    p.Add((0.6f, () => weapons.CurrentWeapon.TryReload()));   // a full magazine: a reload would drop the aim
                    p.Add((weapons.weapons[idx].data.reloadTime + 0.6f, () => AimLog($"{g}_Hip")));
                    p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim)));   // aim on (toggle)
                    p.Add((0.25f, () => AimLog($"{g}_Aim1")));   // part way in
                    p.Add((0.9f, () => AimLog($"{g}_Aim")));
                    for (int k = 0; k < 6; k++) p.Add((0.02f, () => ZombieRush.Core.GameInput.AddTouchLook(new Vector2(60f, 0f))));   // turning while aimed
                    p.Add((0.01f, () => AimLog($"{g}_AimTurn")));
                    p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim)));   // aim off
                    p.Add((0.6f, () => { }));
                }
                return p;
            }

            if (mode == "fpreddot")
            {
                // First person, the red dot gun aimed, then a burst while aimed: where the sight window (front glass) and
                // the HUD dot land on screen at rest and mid-kick. They must move together.
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    MoveToOpenSpot(switcher.transform, true);
                }));
                p.Add((25.0f, () => { }));   // past the loading screen
                int ri = Mathf.Max(0, System.Array.FindIndex(weapons.weapons, w => w != null && w.data != null && w.data.redDotReticle));
                var pose = switcher.GetComponentInChildren<ZombieRush.Player.BodyGunPose>(true);
                var reticle = Object.FindAnyObjectByType<ZombieRush.UI.RedDotReticleUI>(FindObjectsInactive.Include);
                void DotLog(string name)
                {
                    var w = weapons.CurrentWeapon;
                    var vm = w != null ? w.GetComponent<ZombieRush.Weapons.WeaponViewModel>() : null;
                    var rig = vm != null && vm.model != null ? ZombieRush.Weapons.GunRig.Of(vm.model) : null;
                    var fp = ZombieRush.Player.FirstPersonViewmodel.For(cam);
                    string glass = "no sight";
                    if (rig != null && rig.hasSight && rig.GunBone != null && fp != null && fp.Overlay != null)
                    {
                        Vector3 f = fp.Overlay.WorldToViewportPoint(rig.GunBone.TransformPoint(rig.sightFront));
                        Vector3 r = fp.Overlay.WorldToViewportPoint(rig.GunBone.TransformPoint(rig.sightRear));
                        glass = $"front glass {((Vector2)f).ToString("F4")}, rear glass {((Vector2)r).ToString("F4")}";
                    }
                    string dot = pose != null && pose.TryGetRedDot(out Vector2 vp) ? vp.ToString("F4") : "none";
                    string hud = reticle != null && reticle.dot != null ? $"{reticle.dot.rectTransform.anchorMin.ToString("F4")}-{reticle.dot.rectTransform.anchorMax.ToString("F4")} shown {reticle.dot.enabled}" : "-";
                    log.AppendLine($"  {name}: aim {switcher.AimAmount:0.00}, atEye {switcher.ScopedAtEye}, mag {(w != null ? w.CurrentMagazine : -1)}, {glass}, dot {dot}, hud anchors {hud}");
                    Directory.CreateDirectory(Folder);
                    ScreenCapture.CaptureScreenshot($"{Folder}/RedDot_{name}.png");
                }
                p.Add((1.2f, () => { weapons.Unlock(weapons.weapons[ri].data); weapons.SelectWeapon(ri); weapons.RefillAmmo(); }));
                p.Add((0.6f, () => weapons.CurrentWeapon.TryReload()));
                p.Add((weapons.weapons[ri].data.reloadTime + 0.6f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim)));
                p.Add((1.0f, () => DotLog("Rest")));
                p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire)));
                p.Add((0.05f, () => DotLog("Kick1")));
                p.Add((0.15f, () => DotLog("Kick2")));
                p.Add((0.25f, () => DotLog("Kick3")));
                p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire)));
                p.Add((0.8f, () => DotLog("Settled")));
                return p;
            }

            if (mode == "aim")
            {
                // Crosshairs and scope, as the player sees them (Game view, HUD included): each gun in first and
                // third person: standing, running (the spread opens), after a burst (it blooms), and aimed
                // (zoom, or the rifle's scope). No zombies, waves stopped, player can't be hurt.
                p.Add((0.6f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    MoveToOpenSpot(switcher.transform, true);
                }));
                void Game(string name, string note)
                {
                    Directory.CreateDirectory(Folder);
                    ScreenCapture.CaptureScreenshot($"{Folder}/Aim_{name}.png");
                    var w = weapons.CurrentWeapon;
                    log.AppendLine($"  {name}: {note}; spread {(w != null ? w.SpreadDegrees : 0f):0.00} deg, fov {cam.fieldOfView:0.0}, aim {switcher.AimAmount:0.00}, scoped {switcher.Scoped}");
                }
                foreach (var view in new[] { CharacterView.FirstPerson, CharacterView.ThirdPerson })
                {
                    string v = view == CharacterView.FirstPerson ? "FP" : "TP";
                    p.Add((0.5f, () => switcher.SetView(view)));
                    for (int i = 0; i < weapons.weapons.Length; i++)
                    {
                        int idx = i;
                        string g = weapons.weapons[idx].name;
                        p.Add((0.9f, () => { weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); weapons.RefillAmmo(); }));
                        p.Add((0.3f, () => Game($"{v}_{g}_Stand", "standing")));
                        p.Add((0.02f, () => ZombieRush.Core.GameInput.SetTouchMove(new Vector2(0f, 0.75f))));
                        p.Add((0.6f, () => Game($"{v}_{g}_Run", "running")));
                        p.Add((0.02f, () => { ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero); ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire); }));
                        p.Add((0.45f, () => Game($"{v}_{g}_Burst", "firing")));
                        p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire)));
                        p.Add((0.6f, () => { weapons.RefillAmmo(); ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim); }));   // aim on (touch toggle)
                        p.Add((0.5f, () => Game($"{v}_{g}_Aim", "aimed")));
                        p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim)));   // aim off
                        p.Add((0.4f, () => { }));
                    }
                }
                return p;
            }

            ZombieRush.Player.FirstPersonViewmodel.DebugOff = mode == "fpgunsmain";   // test: no overlay camera
            if (mode == "fpgunsmain") mode = "fpguns";
            if (mode == "fpprobe")
            {
                // A stray shape in first person: the pistol held, every magazine body / copy listed against the camera,
                // then Game-view shots with one group of renderers hidden at a time (body gun, camera gun parts, arms).
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    MoveToOpenSpot(switcher.transform, true);
                }));
                int pi = Mathf.Max(0, System.Array.FindIndex(weapons.weapons, w => w != null && w.name.Contains("Pistol")));
                p.Add((1.2f, () => { weapons.Unlock(weapons.weapons[pi].data); weapons.SelectWeapon(pi); weapons.RefillAmmo(); }));
                var hidden = new List<Renderer>();
                void Hide(System.Func<Renderer, bool> pick)
                {
                    foreach (var r in hidden) if (r != null) r.forceRenderingOff = false;
                    hidden.Clear();
                    foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
                        if (pick(r) && !r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
                }
                string PathOf(Transform t) { string s = t.name; var q = t.parent; int k = 0; while (q != null && k < 7) { s = q.name + "/" + s; q = q.parent; k++; } return s; }
                p.Add((0.05f, () =>
                {
                    foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
                    {
                        if (!r.enabled) continue;
                        var lc = cam.transform.InverseTransformPoint(r.bounds.center);
                        if (r.bounds.size.magnitude > 3f || lc.magnitude > 2f) continue;
                        log.AppendLine($"  {PathOf(r.transform)} [{r.GetType().Name}] layer {LayerMask.LayerToName(r.gameObject.layer)}, shadow {r.shadowCastingMode}, off {r.forceRenderingOff}, cam {lc.ToString("F2")}, size {r.bounds.size.ToString("F2")}, mat {(r.sharedMaterial != null ? r.sharedMaterial.name : "-")}");
                    }
                    Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/Probe_0_All.png");
                }));
                p.Add((0.3f, () => { Hide(r => PathOf(r.transform).Contains("BodyGun")); ScreenCapture.CaptureScreenshot($"{Folder}/Probe_1_NoBodyGun.png"); }));
                p.Add((0.3f, () => { Hide(r => PathOf(r.transform).Contains("Main Camera/Pistol")); ScreenCapture.CaptureScreenshot($"{Folder}/Probe_2_NoCameraGun.png"); }));
                p.Add((0.3f, () => { Hide(r => r.name == "FP_Arms"); ScreenCapture.CaptureScreenshot($"{Folder}/Probe_3_NoArms.png"); }));
                p.Add((0.3f, () => { Hide(r => r.gameObject.layer == 0 && (cam.transform.InverseTransformPoint(r.bounds.center)).magnitude < 2f); ScreenCapture.CaptureScreenshot($"{Folder}/Probe_4_NoNearDefault.png"); }));
                p.Add((0.3f, () => Hide(r => false)));
                void GunLog(string tag)
                {
                    var vm = weapons.CurrentWeapon.GetComponent<ZombieRush.Weapons.WeaponViewModel>();
                    if (vm != null && vm.model != null)
                        foreach (var r in vm.model.GetComponentsInChildren<Renderer>(true))
                            if (!(r is ParticleSystemRenderer))
                                log.AppendLine($"  {tag} {r.name}: cam {cam.transform.InverseTransformPoint(r.bounds.center).ToString("F2")}, size {r.bounds.size.ToString("F2")}, active {r.gameObject.activeInHierarchy}");
                    log.AppendLine($"  {tag}: aim {switcher.AimAmount:0.00}, scoped {switcher.Scoped}, atEye {switcher.ScopedAtEye}");
                }
                p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim)));
                p.Add((0.8f, () => { GunLog("aimed"); ScreenCapture.CaptureScreenshot($"{Folder}/Probe_5_Aimed.png"); }));
                p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim)));
                p.Add((0.8f, () => { GunLog("after aim"); ScreenCapture.CaptureScreenshot($"{Folder}/Probe_6_AfterAim.png"); }));
                p.Add((0.02f, () => ZombieRush.Core.GameInput.SetTouchMove(new Vector2(0f, 0.75f))));
                p.Add((0.6f, () => { GunLog("running"); ScreenCapture.CaptureScreenshot($"{Folder}/Probe_7_Run.png"); ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero); }));
                p.Add((0.3f, () => switcher.SetView(CharacterView.ThirdPerson)));
                p.Add((1.0f, () => switcher.SetView(CharacterView.FirstPerson)));
                p.Add((1.0f, () => { GunLog("after TPP"); ScreenCapture.CaptureScreenshot($"{Folder}/Probe_8_AfterTPP.png"); }));
                int ri = Mathf.Max(0, System.Array.FindIndex(weapons.weapons, w => w != null && w.name.Contains("Rifle")));
                p.Add((0.1f, () => { weapons.Unlock(weapons.weapons[ri].data); weapons.SelectWeapon(ri); }));
                p.Add((1.2f, () => { weapons.SelectWeapon(pi); }));
                p.Add((1.2f, () => { GunLog("after swap"); ScreenCapture.CaptureScreenshot($"{Folder}/Probe_9_AfterSwap.png"); }));
                p.Add((0.1f, () => weapons.CurrentWeapon.TryReload()));
                p.Add((2.0f, () => { GunLog("after reload"); ScreenCapture.CaptureScreenshot($"{Folder}/Probe_10_AfterReload.png"); }));
                return p;
            }

            if (mode == "fparms" || mode.StartsWith("fparms "))
            {
                // First-person arms check (pistol): Game-view shots held and mid reload, and where the arms file sits
                // against the camera: its root, Gun bone, every renderer, the overlay camera's view angle, skinning.
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                }));
                string gname = mode.Length > 7 ? mode.Substring(7).Trim() : "Pistol";
                int pi = Mathf.Max(0, System.Array.FindIndex(weapons.weapons, w => w != null && w.name.Contains(gname)));
                p.Add((25.0f, () => { weapons.Unlock(weapons.weapons[pi].data); weapons.SelectWeapon(pi); weapons.RefillAmmo(); }));   // past the loading screen (slow after a reimport)
                p.Add((2.0f, () => { weapons.SelectWeapon(pi); log.AppendLine($"  holding {weapons.CurrentWeapon?.name}"); }));
                p.Add((3.0f, () => { }));
                void BakeObj(SkinnedMeshRenderer sk, string path)
                {
                    // the mesh exactly as Unity bends it this frame, in camera space (x right, y up, z ahead)
                    var m = new Mesh(); sk.BakeMesh(m, true);
                    var sb = new StringBuilder();
                    foreach (var v in m.vertices) { var c = cam.transform.InverseTransformPoint(sk.transform.TransformPoint(v)); sb.AppendLine($"v {c.x:F5} {c.y:F5} {c.z:F5}"); }
                    var tr = m.triangles;
                    for (int i = 0; i < tr.Length; i += 3) sb.AppendLine($"f {tr[i] + 1} {tr[i + 1] + 1} {tr[i + 2] + 1}");
                    File.WriteAllText(path, sb.ToString());
                    Object.Destroy(m);
                }
                void ArmsLog(string tag)
                {
                    foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                        log.AppendLine($"  {tag} camera {c.name}: fov {c.fieldOfView:0.00}, aspect {c.aspect:0.000}, near {c.nearClipPlane:0.000}, enabled {c.enabled}, pos {c.transform.position.ToString("F3")}");
                    foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    {
                        if (!t.name.StartsWith("FirstPersonArms_") || !t.gameObject.activeInHierarchy) continue;
                        log.AppendLine($"  {tag} {t.name}: parent {t.parent?.name}, local {t.localPosition.ToString("F3")} {t.localEulerAngles.ToString("F1")} scale {t.localScale.ToString("F3")}, lossy {t.lossyScale.ToString("F4")}, parent local {t.parent?.localPosition.ToString("F3")} {t.parent?.localEulerAngles.ToString("F1")}");
                        foreach (var c in t.GetComponentsInChildren<Transform>(true))
                            if (c.name == "Gun" || c.name == "FP_Rig" || c.name == "Weapon_55" || c.name == "r_wrist_42" || c.name == "cam_controller_50")
                                log.AppendLine($"    {c.name}: cam {cam.transform.InverseTransformPoint(c.position).ToString("F3")}, local scale {c.localScale.ToString("F4")}, lossy {c.lossyScale.ToString("F4")}");
                        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                        {
                            var sk = r as SkinnedMeshRenderer;
                            if (sk != null && t.name == "FirstPersonArms_" + gname) BakeObj(sk, $"Temp/FPA_{r.name}.obj");
                            log.AppendLine($"    renderer {r.name}: on {r.enabled && !r.forceRenderingOff}, layer {LayerMask.LayerToName(r.gameObject.layer)}, cam {cam.transform.InverseTransformPoint(r.bounds.center).ToString("F3")}, size {r.bounds.size.ToString("F3")}, mats {string.Join("/", System.Linq.Enumerable.Select(r.sharedMaterials, m => m != null ? m.name : "-"))}" +
                                           (sk != null ? $", quality {sk.quality}, bones {sk.bones.Length}, root {sk.rootBone?.name}, mesh {sk.sharedMesh?.name} bw/v {(sk.sharedMesh != null ? sk.sharedMesh.GetBonesPerVertex().Length : 0)}" : ""));
                        }
                    }
                    log.AppendLine($"  {tag} QualitySettings: level {QualitySettings.names[QualitySettings.GetQualityLevel()]}, skinWeights {QualitySettings.skinWeights}");
                }
                // hip view, not aiming (the aim button is a toggle and can be left on from an earlier run)
                p.Add((0.05f, () => { log.AppendLine($"  aim before {switcher.AimAmount:0.00}"); if (switcher.AimAmount > 0.5f) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim); }));
                p.Add((1.0f, () => { log.AppendLine($"  aim now {switcher.AimAmount:0.00}, zoom {switcher.ViewmodelZoom:0.00}"); ArmsLog("held"); Directory.CreateDirectory(Folder); ScreenCapture.CaptureScreenshot($"{Folder}/FPA_{gname}_Held.png"); }));
                p.Add((0.3f, () => weapons.CurrentWeapon.TryReload()));
                p.Add((0.6f, () => ScreenCapture.CaptureScreenshot($"{Folder}/FPA_{gname}_Reload.png")));
                p.Add((2.0f, () => { }));
                return p;
            }

            if (mode == "results")
            {
                // The animated results screen: a few kills, the player dies, shots through the sequence (Docs/Look/RES_*.png).
                // It changes the editor profile's rank points and coins: back up the editor prefs first.
                p.Add((0.6f, () => { switcher.SetView(CharacterView.FirstPerson); Directory.CreateDirectory(Folder); switcher.GetComponent<PlayerHealth>().forwardDamage = (a, src) => { }; }));
                p.Add((25.0f, () => { }));
                for (int i = 0; i < 6; i++) p.Add((1.0f, () => { foreach (var z in ZombieRush.Zombie.ZombieHealth.Active.ToArray()) if (z != null && !z.IsDead) { z.Kill(true); break; } log.AppendLine($"  res kill step: kills {ZombieRush.Core.ScoreKeeper.Kills} active {ZombieRush.Zombie.ZombieHealth.Active.Count}"); }));
                p.Add((1.0f, () => { var hp = switcher.GetComponent<PlayerHealth>(); hp.forwardDamage = null; hp.TakeDamage(1e7f); }));
                foreach (var (sec, tag) in new[] { (0.9f, "1_pop"), (1.1f, "2_rp"), (1.2f, "3_hold"), (1.0f, "4_move"), (1.0f, "5_cards"), (2.5f, "6_end"), (1.0f, "7_final") })
                {
                    string tg = tag;
                    p.Add((sec, () =>
                    {
                        ScreenCapture.CaptureScreenshot($"{Folder}/RES_{tg}.png");
                        var rs = Object.FindAnyObjectByType<ZombieRush.UI.ResultsScreenUI>();
                        var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                        log.AppendLine($"  res {tg}: now {Time.unscaledTime:0.00} t0 {typeof(ZombieRush.UI.ResultsScreenUI).GetField("t0", bf)?.GetValue(rs)} skipped {typeof(ZombieRush.UI.ResultsScreenUI).GetField("skipped", bf)?.GetValue(rs)} " +
                                       $"enabled {rs?.enabled} state {ZombieRush.Core.GameManager.Instance?.State} kills {ZombieRush.Core.ScoreKeeper.Kills} timeScale {Time.timeScale}");
                    }));
                }
                p.Add((0.6f, () => { }));
                return p;
            }

            if (mode == "perimeter")
            {
                // The walled play area in game: the zone opened to full size, then shots from the base yard, a checkpoint
                // at the wall, a corner tower and up at the sky (Docs/Look/PER_*.png). The player takes no damage.
                var zoneP = ZombieRush.World.ZoneManager.Instance;
                Vector3 baseP = zoneP != null && zoneP.playerBase != null ? zoneP.playerBase.position : Vector3.zero;
                void PutAt(Vector3 rel, Vector3 lookRel, float pitch)
                {
                    var cc = switcher.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    var to = baseP + rel; var t = Terrain.activeTerrain;
                    if (t != null) to.y = t.SampleHeight(to) + t.transform.position.y + 0.1f;
                    switcher.transform.position = to;
                    if (cc != null) cc.enabled = true;
                    var look = (baseP + lookRel) - to; look.y = 0f;
                    if (look.sqrMagnitude > 0.01f) switcher.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
                    SetPitch(player, pitch);
                }
                p.Add((0.6f, () => { switcher.SetView(CharacterView.FirstPerson); Directory.CreateDirectory(Folder); switcher.GetComponent<PlayerHealth>().forwardDamage = (a, src) => { }; }));
                p.Add((22.0f, () => { if (zoneP != null) zoneP.SetNetRadius(zoneP.maxRadius, true); foreach (var z in ZombieRush.Zombie.ZombieHealth.Active.ToArray()) if (z != null && !z.IsDead) z.Kill(false); }));
                var shotsP = new (string tag, Vector3 at, Vector3 look, float pitch)[]
                {
                    ("Base", new Vector3(-8f, 0f, -30f), new Vector3(0f, 0f, 0f), -10f),
                    ("BaseTower", new Vector3(14f, 0f, 30f), new Vector3(-10f, 0f, 60f), -14f),
                    ("Checkpoint", new Vector3(52f, 0f, 112f), new Vector3(52f, 0f, 146f), -6f),
                    ("Street", new Vector3(-30f, 0f, -52f), new Vector3(-146f, 0f, -52f), -6f),
                    ("Corner", new Vector3(110f, 0f, -110f), new Vector3(146f, 0f, -146f), -12f),
                    ("Moon", new Vector3(0f, 0f, -40f), new Vector3(26f, 0f, 40f), -28f),
                };
                foreach (var s in shotsP)
                {
                    var sh = s;
                    p.Add((1.2f, () => PutAt(sh.at, sh.look, sh.pitch)));
                    p.Add((0.8f, () => ScreenCapture.CaptureScreenshot($"{Folder}/PER_{sh.tag}.png")));
                }
                p.Add((0.6f, () => { switcher.GetComponent<PlayerHealth>().forwardDamage = null; }));
                return p;
            }

            if (mode == "skies")
            {
                // Every sky theme in Assets/Data/SkyThemeConfig.asset, applied at runtime (the scene is not changed):
                // a shot toward the moon and one toward the base each (Docs/Look/SKY_<name>_Moon.png, _Base.png).
                var skyCfg = AssetDatabase.LoadAssetAtPath<ZombieRush.Data.SkyThemeConfig>("Assets/Data/SkyThemeConfig.asset");
                var safeB = ZombieRush.World.SafeBase.Instance;
                p.Add((0.6f, () => { switcher.SetView(CharacterView.FirstPerson); Directory.CreateDirectory(Folder); switcher.GetComponent<PlayerHealth>().forwardDamage = (a, src) => { }; }));
                p.Add((22.0f, () => { foreach (var z in ZombieRush.Zombie.ZombieHealth.Active.ToArray()) if (z != null && !z.IsDead) z.Kill(false); MoveToOpenSpot(switcher.transform, true); }));
                if (skyCfg != null)
                    foreach (var th in skyCfg.themes)
                    {
                        var theme = th;
                        p.Add((0.8f, () =>
                        {
                            ZombieRush.Data.SkyThemeConfig.Apply(theme);
                            var m = new Vector3(0.262f, 0f, 0.807f);
                            switcher.transform.rotation = Quaternion.LookRotation(m.normalized, Vector3.up);
                            SetPitch(player, -18f);
                        }));
                        p.Add((0.6f, () => ScreenCapture.CaptureScreenshot($"{Folder}/SKY_{theme.name}_Moon.png")));
                        p.Add((0.4f, () =>
                        {
                            if (safeB != null) { var to = safeB.Center - switcher.transform.position; to.y = 0f; if (to.sqrMagnitude > 0.01f) switcher.transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up); }
                            SetPitch(player, -8f);
                        }));
                        p.Add((0.6f, () => ScreenCapture.CaptureScreenshot($"{Folder}/SKY_{theme.name}_Base.png")));
                    }
                p.Add((0.6f, () => { if (skyCfg != null && skyCfg.themes.Length > 0) ZombieRush.Data.SkyThemeConfig.Apply(skyCfg.themes[Mathf.Clamp(skyCfg.current, 0, skyCfg.themes.Length - 1)]); }));
                return p;
            }

            if (mode == "pitstop")
            {
                // Pit-stop rules (BaseGatesConfig.pitStop): the gap between waves, the base power draining while the
                // player is inside during a wave, the fence failing at zero, the power coming back after leaving.
                // Log lines "  pit t=..." and shots Docs/Look/PIT_*.png. The player takes no damage.
                var gates = ZombieRush.World.BaseGates.Instance;
                var safe = ZombieRush.World.SafeBase.Instance;
                float lastDone = -1f; string gapLog = "";
                System.Action<int, float> onDone = (w, b) => { lastDone = Time.time; };
                System.Action<int> onStart = w => { if (lastDone > 0f) gapLog += $" wave {w} started {Time.time - lastDone:0.0}s after the last kill;"; };
                void Put(Vector3 to)
                {
                    var cc = switcher.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    switcher.transform.position = to;
                    if (cc != null) cc.enabled = true;
                }
                void FaceBase()
                {
                    if (safe == null) return;
                    var to = safe.Center - switcher.transform.position; to.y = 0f;
                    if (to.sqrMagnitude > 0.01f) switcher.transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
                    SetPitch(player, -14f);
                }
                void Status(string tag) { var hp = switcher.GetComponent<PlayerHealth>(); if (hp != null) hp.Heal(100000f); log.AppendLine($"  pit {tag}: wave {Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>()?.CurrentWave} phase {gates?.Phase} " +
                    $"power {gates?.PowerShare:P0} down {gates?.PowerDown} inBase {switcher.GetComponent<PlayerHealth>().InSafeBase} lockedOut {switcher.GetComponent<PlayerHealth>().LockedOut} " +
                    $"protected {switcher.GetComponent<PlayerHealth>().Protected} alive {ZombieRush.Zombie.ZombieHealth.Active.Count} " +
                    $"[dead {switcher.GetComponent<PlayerHealth>().IsDead} state {ZombieRush.Core.GameManager.Instance?.State} pitStop {gates?.PitStop} raw {typeof(ZombieRush.World.BaseGates).GetField("power", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(gates)} " +
                    $"inside {typeof(ZombieRush.World.BaseGates).GetField("someoneInside", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(gates)} " +
                    $"secs {gates?.config.powerSeconds} server {ZombieRush.Net.NetSession.IsServer} running {ZombieRush.Net.NetSession.IsRunning} all {PlayerHealth.All.Count} sameBase {gates?.safeBase == ZombieRush.World.SafeBase.Instance} enabled {gates?.isActiveAndEnabled}]"); }
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    switcher.GetComponent<PlayerHealth>().forwardDamage = (a, src) => { };   // immune while outside (test only)
                    ZombieRush.Core.GameEvents.OnWaveCompleted += onDone; ZombieRush.Core.GameEvents.OnWaveStarted += onStart;
                    Directory.CreateDirectory(Folder);
                }));
                p.Add((25.0f, () => Status("after loading (outside, fight started)")));
                // finish wave 1 at once and time the gap to wave 2
                for (int i = 0; i < 14; i++) p.Add((1.0f, () => { Status("clearing"); if (lastDone < 0f) foreach (var z in ZombieRush.Zombie.ZombieHealth.Active.ToArray()) if (z != null && !z.IsDead) z.Kill(true); }));
                p.Add((8.0f, () => { Status("8 s after clearing wave 1"); log.AppendLine("  pit gap:" + gapLog); }));
                p.Add((0.8f, () => FaceBase()));
                p.Add((0.4f, () => ScreenCapture.CaptureScreenshot($"{Folder}/PIT_Emblem_Full.png")));
                // into the base during wave 2
                p.Add((0.5f, () => { switcher.GetComponent<PlayerHealth>().forwardDamage = null; if (safe != null && safe.playerStart != null) Put(safe.playerStart.position); }));
                for (int i = 0; i < 12; i++) { int k = i; p.Add((2.0f, () => { Status($"inside +{(k + 1) * 2}s"); if (k == 4) ScreenCapture.CaptureScreenshot($"{Folder}/PIT_Inside.png"); if (k == 11) ScreenCapture.CaptureScreenshot($"{Folder}/PIT_PowerDown.png"); })); }
                // back out and wait for the power to come back
                p.Add((0.5f, () => { switcher.GetComponent<PlayerHealth>().forwardDamage = (a, src) => { }; MoveToOpenSpot(switcher.transform, true); }));
                p.Add((0.3f, () => FaceBase()));
                for (int i = 0; i < 8; i++) { int k = i; p.Add((2.0f, () => { FaceBase(); Status($"outside +{(k + 1) * 2}s"); if (k == 0) ScreenCapture.CaptureScreenshot($"{Folder}/PIT_Emblem_Down.png"); if (k == 6) ScreenCapture.CaptureScreenshot($"{Folder}/PIT_Emblem_Low.png"); })); }
                p.Add((0.5f, () => { ScreenCapture.CaptureScreenshot($"{Folder}/PIT_Outside.png"); ZombieRush.Core.GameEvents.OnWaveCompleted -= onDone; ZombieRush.Core.GameEvents.OnWaveStarted -= onStart; switcher.GetComponent<PlayerHealth>().forwardDamage = null; }));
                return p;
            }

            if (mode == "gfxoptions")
            {
                // The Options screen with the graphics rows, then the same view on every preset (Docs/Look/GFX_*.png).
                // The player's own graphics choice is put back at the end.
                int keepPreset = 0; ZombieRush.Data.GraphicsConfig.Choice keepChoice = default;
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    keepPreset = ZombieRush.Core.GraphicsQuality.Preset; keepChoice = ZombieRush.Core.GraphicsQuality.Current;
                    Directory.CreateDirectory(Folder);
                }));
                p.Add((25.0f, () => { }));   // past the loading screen
                p.Add((0.5f, () => SetPitch(player, 4f)));
                p.Add((1.0f, () => { var o = Object.FindAnyObjectByType<ZombieRush.UI.OptionsMenuUI>(FindObjectsInactive.Include); if (o != null) o.Open(); }));
                p.Add((0.5f, () => ScreenCapture.CaptureScreenshot($"{Folder}/GFX_Options.png")));
                p.Add((0.5f, () => { var o = Object.FindAnyObjectByType<ZombieRush.UI.OptionsMenuUI>(FindObjectsInactive.Include); if (o != null) o.CloseSilently(); }));
                var names = ZombieRush.Core.GraphicsQuality.PresetNames;
                for (int i = 0; i < names.Length; i++)
                {
                    int k = i; string n = names[i];
                    p.Add((1.5f, () => { ZombieRush.Core.GraphicsQuality.SetPreset(k); log.AppendLine($"  preset {n}: render scale {(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)?.renderScale}"); }));
                    p.Add((0.5f, () => ScreenCapture.CaptureScreenshot($"{Folder}/GFX_{n}.png")));
                }
                p.Add((0.5f, () => { if (keepPreset >= 0) ZombieRush.Core.GraphicsQuality.SetPreset(keepPreset); else ZombieRush.Core.GraphicsQuality.SetChoice(keepChoice); }));
                return p;
            }

            if (mode == "benchmarker")
            {
                // The workbench sign and floor ring as the player sees them: far, near and at the bench, first with no
                // scrap (idle cyan UPGRADES), then with enough for an upgrade (gold UPGRADE READY). Docs/Look/BM_*.png
                var wb = Object.FindAnyObjectByType<ZombieRush.World.Workbench>();
                void StandAt(float metres)
                {
                    if (wb == null) return;
                    var fwd = Vector3.ProjectOnPlane(wb.transform.forward, Vector3.up).normalized;
                    var spot = wb.transform.position + fwd * metres;
                    var cc = switcher.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    switcher.transform.SetPositionAndRotation(new Vector3(spot.x, switcher.transform.position.y, spot.z), Quaternion.LookRotation(-fwd, Vector3.up));
                    if (cc != null) cc.enabled = true;
                    SetPitch(player, metres > 4f ? -4f : 8f);
                }
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    Directory.CreateDirectory(Folder);
                }));
                p.Add((25.0f, () => { }));   // past the loading screen
                // gates as before the first wave (sealed gates keep an outside player out of the base)
                p.Add((0.5f, () => { var bg = ZombieRush.World.BaseGates.Instance; if (bg != null) bg.Apply(ZombieRush.World.GatePhase.Idle, false, 0f); }));
                foreach (var (tag, m) in new[] { ("Far", 9f), ("Near", 3.5f), ("AtBench", 1.4f) })
                {
                    var tg = tag; var mm = m;
                    p.Add((1.2f, () => StandAt(mm)));
                    p.Add((0.3f, () => ScreenCapture.CaptureScreenshot($"{Folder}/BM_Idle_{tg}.png")));
                }
                p.Add((0.5f, () => { var cur = PlayerCurrency.Instance; if (cur != null) cur.AddCoins(5000); log.AppendLine($"  bench marker: scrap added, affordable {ZombieRush.UI.WorkbenchUI.AnyAffordable()}"); }));
                foreach (var (tag, m) in new[] { ("Far", 9f), ("Near", 3.5f) })
                {
                    var tg = tag; var mm = m;
                    p.Add((1.2f, () => StandAt(mm)));
                    p.Add((0.3f, () => ScreenCapture.CaptureScreenshot($"{Folder}/BM_Ready_{tg}.png")));
                }
                p.Add((0.5f, () => { }));
                return p;
            }

            if (mode == "playtest" || mode.StartsWith("playtest "))
            {
                // A short real fight in first person, saved as frames (Docs/Look/Playtest/f_###.png) for a video:
                // the chosen gun (default Rifle) against wave 1, hip fire, a reload, aimed fire, another reload.
                // The player takes no damage so the run always finishes; the camera turns toward the nearest zombie.
                string gname = mode.Length > 9 ? mode.Substring(9).Trim() : "Rifle";
                string dir = $"{Folder}/Playtest";
                const int Frames = 240; const float FrameWait = 0.1f;
                int pi = Mathf.Max(0, System.Array.FindIndex(weapons.weapons, w => w != null && w.name.Contains(gname)));
                bool firing = false;
                void Fire(bool on)
                {
                    if (on == firing) return;
                    firing = on;
                    if (on) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire);
                    else ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire);
                }
                ZombieRush.Zombie.ZombieHealth Nearest(float range)
                {
                    ZombieRush.Zombie.ZombieHealth best = null; float bd = range;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>())
                    {
                        if (z == null || z.IsDead) continue;
                        float d = Vector3.Distance(z.transform.position, switcher.transform.position);
                        if (d < bd) { bd = d; best = z; }
                    }
                    return best;
                }
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "f_*.png")) File.Delete(f);
                    Directory.CreateDirectory(dir);
                }));
                p.Add((25.0f, () => { weapons.Unlock(weapons.weapons[pi].data); weapons.SelectWeapon(pi); weapons.RefillAmmo(); }));   // past the loading screen
                p.Add((1.5f, () =>
                {
                    weapons.SelectWeapon(pi); weapons.RefillAmmo();
                    if (switcher.AimAmount > 0.5f) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim);
                    // bring a few zombies into view: 14 to 24 m ahead, spread left to right
                    var fwd = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    int n = 0;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>())
                    {
                        if (z == null || z.IsDead || n >= 5) continue;
                        var spot = switcher.transform.position + Quaternion.Euler(0f, -30f + n * 15f, 0f) * fwd * (14f + n * 2.5f);
                        if (!UnityEngine.AI.NavMesh.SamplePosition(spot, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                        var ag = z.GetComponent<UnityEngine.AI.NavMeshAgent>();
                        if (ag != null && ag.enabled) ag.Warp(hit.position); else z.transform.position = hit.position;
                        n++;
                    }
                    log.AppendLine($"  playtest: {weapons.CurrentWeapon?.name}, {n} zombies brought ahead");
                }));
                for (int i = 0; i < Frames; i++)
                {
                    int k = i;
                    p.Add((FrameWait, () =>
                    {
                        var w = weapons.CurrentWeapon;
                        if (k == 95 || k == 200) { Fire(false); w.TryReload(); log.AppendLine($"  frame {k}: reload ({w.CurrentMagazine} in the magazine)"); }
                        if (k == 125 || k == 185) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim);   // aim on, aim off
                        bool reloading = w.ReloadProgress > 0f && w.ReloadProgress < 1f;
                        var z = Nearest(40f);
                        if (z != null)
                        {
                            Vector3 to = z.transform.position + Vector3.up * 1.3f - cam.transform.position;
                            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                            float cur = switcher.transform.eulerAngles.y;
                            switcher.transform.rotation = Quaternion.Euler(0f, Mathf.MoveTowardsAngle(cur, yaw, 6f), 0f);
                            float pitch = -Mathf.Asin(Mathf.Clamp(to.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                            SetPitch(player, pitch);
                        }
                        bool onTarget = z != null && Mathf.Abs(Mathf.DeltaAngle(switcher.transform.eulerAngles.y,
                            Mathf.Atan2(z.transform.position.x - cam.transform.position.x, z.transform.position.z - cam.transform.position.z) * Mathf.Rad2Deg)) < 4f;
                        bool burst = (k % 10) < 6 && !(k >= 95 && k < 125) && !(k >= 200 && k < 225);
                        if (w.CurrentMagazine <= 0 && !reloading) { Fire(false); w.TryReload(); }
                        Fire(onTarget && burst && !reloading && w.CurrentMagazine > 0);
                        ScreenCapture.CaptureScreenshot($"{dir}/f_{k:000}.png");
                    }));
                }
                p.Add((0.3f, () =>
                {
                    Fire(false);
                    if (switcher.AimAmount > 0.5f) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim);
                    int alive = 0; foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) if (!z.IsDead) alive++;
                    log.AppendLine($"  playtest end: {weapons.CurrentWeapon?.CurrentMagazine} in the magazine, {alive} zombies alive");
                }));
                return p;
            }

            if (mode == "fpguns")
            {
                // First person, each gun: held, a shot, and a reload in five frames, as the player sees them.
                // No zombies: the waves are stopped and the ones out there removed, so nothing interrupts.
                p.Add((0.6f, () =>
                {
                    switcher.SetView(CharacterView.FirstPerson);
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                }));
                int n = weapons.weapons.Length;
                for (int i = 0; i < n; i++)
                {
                    int idx = i;
                    string g = weapons.weapons[idx].name;
                    p.Add((0.9f, () =>
                    {
                        int before = weapons.CurrentIndex;
                        weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); weapons.RefillAmmo();
                        log.AppendLine($"  select {g} (slot {idx}): was slot {before}, now slot {weapons.CurrentIndex} ({weapons.CurrentWeapon?.name}), unlocked {weapons.IsUnlocked(weapons.weapons[idx].data)}, controllers {Object.FindObjectsByType<PlayerWeaponController>().Length}");
                    }));
                    p.Add((0.05f, () =>
                    {
                        log.AppendLine($"  {g} before shot: slot {weapons.CurrentIndex} ({weapons.CurrentWeapon?.name}), active guns: " +
                                       string.Join(",", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(weapons.weapons, w => w != null && w.gameObject.activeInHierarchy), w => w.name)));
                        Shot(cam, $"FPG_{g}_Hold");
                        // the real Game view as well: it shows every camera the way the player sees it (the overlay included)
                        ScreenCapture.CaptureScreenshot($"{Folder}/FPG_{g}_Hold_Game.png");
                        var ar = switcher.GetComponentInChildren<WeaponAimRig>(); log.AppendLine($"  {g} hold: {(ar != null ? ar.Describe() : "")}");
                        log.AppendLine("  " + g + " viewmodel: " + ViewmodelReport(switcher, cam));
                        var vm = weapons.CurrentWeapon.GetComponent<ZombieRush.Weapons.WeaponViewModel>();
                        if (vm != null && vm.model != null)
                            foreach (var r in vm.model.GetComponentsInChildren<Renderer>(true))
                                log.AppendLine($"    renderer {r.name}: active {r.gameObject.activeInHierarchy}, enabled {r.enabled}, layer {LayerMask.LayerToName(r.gameObject.layer)}, " +
                                               $"cam culls {(cam.cullingMask & (1 << r.gameObject.layer)) != 0}, in camera {cam.transform.InverseTransformPoint(r.bounds.center).ToString("F2")}, size {r.bounds.size.ToString("F2")}, scale {r.transform.lossyScale.ToString("F3")}");
                    }));
                    p.Add((0.02f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire)));
                    p.Add((0.06f, () => Shot(cam, $"FPG_{g}_Fire")));
                    p.Add((0.3f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire)));
                    p.Add((0.3f, () => weapons.CurrentWeapon.TryReload()));
                    float rt = Mathf.Max(0.6f, weapons.weapons[idx].data.reloadTime);
                    for (int k = 0; k < 5; k++) { int f = k; p.Add((rt / 5.5f, () => { Shot(cam, $"FPG_{g}_Reload{f}"); var ar = switcher.GetComponentInChildren<WeaponAimRig>(); log.AppendLine($"  {g} reload {f}: progress {weapons.CurrentWeapon.ReloadProgress:0.00}, {(ar != null ? ar.Describe() : "")}"); })); }
                    p.Add((0.5f, () => { }));
                }
                return p;
            }

            if (mode == "poison")
            {
                // The poison zombie for real: a Ghoul 11 m away with its AI on spits at the player.
                // Wide side shots of the glob, the puddle and later the death cloud, with the player's health.
                GameObject z = null;
                var ph = switcher.GetComponent<PlayerHealth>();
                Vector3 mid = Vector3.zero, side = Vector3.right;
                void Wide(string tag)
                {
                    var go = new GameObject("CaptureCam");
                    try
                    {
                        var cam = go.AddComponent<Camera>();
                        cam.fieldOfView = 50f;
                        go.transform.position = mid + side * 11f + Vector3.up * 3.5f;
                        go.transform.LookAt(mid + Vector3.up * 0.8f);
                        Shot(cam, $"Poison_{tag}");
                    }
                    finally { Object.DestroyImmediate(go); }
                    var a = z != null ? z.GetComponentInChildren<Animator>() : null;
                    var ci = a != null ? a.GetCurrentAnimatorClipInfo(0) : null;
                    log.AppendLine($"  {tag}: player hp {(ph != null ? ph.CurrentHealth : -1f):0}, ghoul {(ci != null && ci.Length > 0 ? ci[0].clip.name : "-")}, " +
                                   $"globs {Object.FindObjectsByType<ZombieRush.Zombie.AcidGlob>().Length}, " +
                                   $"zones {string.Join(" ", Object.FindObjectsByType<ZombieRush.Zombie.ToxicZone>().Select(t => t.name))}");
                }
                p.Add((0.5f, () =>
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie_Ghoul.prefab");
                    Vector3 f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    z = Object.Instantiate(pf, switcher.transform.position + f * 11f, Quaternion.LookRotation(-f, Vector3.up));
                    var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                    var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.alwaysHunt = true;
                    mid = switcher.transform.position + f * 5.5f;
                    side = Vector3.Cross(Vector3.up, f).normalized;
                }));
                for (int k = 0; k < 20; k++) { int kk = k; p.Add((0.3f, () => Wide($"Spit_{kk:00}"))); }
                p.Add((0.3f, () => { if (z != null) z.GetComponent<ZombieRush.Zombie.ZombieHealth>().Kill(false); }));
                for (int k = 0; k < 8; k++) { int kk = k; p.Add((0.4f, () => Wide($"Death_{kk:00}"))); }
                p.Add((0.1f, () => { if (z != null) Object.Destroy(z); }));
                return p;
            }

            if (mode.StartsWith("anims"))
            {
                // Each animation as a sequence: a held zombie 3 m in front, frames over the clip.
                string zname = mode.Contains(":") ? mode.Substring(mode.IndexOf(':') + 1) : "Wanderer";
                GameObject z = null;
                p.Add((0.5f, () =>
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Zombie_{zname}.prefab");
                    Vector3 f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    z = Object.Instantiate(pf, switcher.transform.position + f * 4f, Quaternion.LookRotation(-f, Vector3.up));
                    var rz = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>(); if (rz != null) rz.enabled = false;
                    var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>(); if (ai != null) ai.enabled = false;
                    var cc = z.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
                    switcher.transform.position -= f * 3f; // player out of the shot
                }));
                var seq = new (string label, System.Action<ZombieRush.Zombie.ZombieHealth> act, int frames, float step)[]
                {
                    ("Idle", h => h.Anim.SetSpeed(0f), 3, 0.6f),
                    ("Walk", h => h.Anim.SetSpeed(0.5f), 5, 0.22f),
                    ("Run", h => h.Anim.SetSpeed(1f), 5, 0.15f),
                    ("Attack", h => { h.Anim.SetSpeed(0f); h.Anim.TriggerAttack(); }, 7, 0.2f),
                    ("Spit", h => { h.Anim.SetSpeed(0f); h.Anim.TriggerSpit(); }, 7, 0.24f),
                    ("Hit", h => h.Anim.TriggerHit(), 6, 0.08f),
                    ("Die", h => h.Anim.TriggerDie(), 9, 0.32f),
                };
                foreach (var (label, act, frames, step) in seq)
                {
                    bool oneShot = label == "Attack" || label == "Spit" || label == "Hit" || label == "Die";
                    if (oneShot) p.Add((0.8f, () => z.GetComponent<ZombieRush.Zombie.ZombieHealth>().Anim.SetSpeed(0f))); // settle in idle first
                    p.Add((label == "Idle" ? 0.8f : oneShot ? 0.05f : 0.6f, () => act(z.GetComponent<ZombieRush.Zombie.ZombieHealth>())));
                    for (int k = 0; k < frames; k++)
                    {
                        int f = k;
                        p.Add((step, () =>
                        {
                            Side(z.transform, $"Anim_{zname}_{label}_{f}_Side", 90f);
                            Side(z.transform, $"Anim_{zname}_{label}_{f}_Front", 15f);
                            var a = z.GetComponentInChildren<Animator>();
                            var ci = a.GetCurrentAnimatorClipInfo(0);
                            log.AppendLine($"  {label} {f}: {(ci.Length > 0 ? ci[0].clip.name : "-")} t={a.GetCurrentAnimatorStateInfo(0).normalizedTime:0.00}");
                        }));
                    }
                }
                p.Add((0.1f, () => Object.Destroy(z)));
                return p;
            }

            if (mode == "yaku" || mode.StartsWith("zombie"))
            {
                // A real Yaku walks at the player (foot slide measured), then a held one shows each animation.
                GameObject z = null;
                GameObject Fresh(float dist)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>(
                        $"Assets/Prefabs/Zombie_{(mode.Contains(":") ? mode.Substring(mode.IndexOf(':') + 1) : "Wanderer")}.prefab");
                    Vector3 f = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    var go = Object.Instantiate(pf, switcher.transform.position + f * dist, Quaternion.LookRotation(-f, Vector3.up));
                    go.name = "Zombie (CAPTURE)";
                    var rz = go.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>();
                    if (rz != null) rz.enabled = false;
                    return go;
                }
                p.Add((0.5f, () =>
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                        $"Assets/Prefabs/Zombie_{(mode.Contains(":") ? mode.Substring(mode.IndexOf(':') + 1) : "Wanderer")}.prefab");
                    Vector3 fwd = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    Vector3 pos = switcher.transform.position + fwd * 18f; // beyond run distance: it walks first
                    if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
                    z = Object.Instantiate(prefab, pos, Quaternion.LookRotation(-fwd, Vector3.up));
                    z.name = "Zombie_Yaku (CAPTURE)";
                    var rise = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>();
                    if (rise != null) rise.enabled = false;
                }));
                p.Add((0.6f, () => StartSlide(z.transform)));
                for (int k = 0; k < 4; k++)
                {
                    int f = k;
                    p.Add((0.3f, () => { if (z != null) { Side(z.transform, $"Yaku_Approach_{f}", 90f); LogZombie(z, $"Yaku_Approach_{f}"); } }));
                }
                p.Add((0.1f, () => StopSlide("Yaku_Approach")));
                // Held in place on the open ground 3 m in front of the player: rest pose first
                // (animator off = exactly what the model file holds), then each animation.
                p.Add((0.8f, () =>
                {
                    if (z == null) z = Fresh(3f); // the first one reached the player and was killed
                    var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>();
                    if (ai != null) ai.enabled = false;
                    var cc = z.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    Vector3 fwd = Vector3.ProjectOnPlane(switcher.transform.forward, Vector3.up).normalized;
                    z.transform.SetPositionAndRotation(switcher.transform.position + fwd * 3f, Quaternion.LookRotation(-fwd, Vector3.up));
                    switcher.transform.position -= fwd * 2f; // player out of the shot
                    z.GetComponentInChildren<Animator>().enabled = false;
                }));
                p.Add((0.3f, () => { Side(z.transform, "Yaku_RestPose_Front", 0f); Side(z.transform, "Yaku_RestPose_Side", 90f); }));
                p.Add((0.3f, () =>
                {
                    z.GetComponentInChildren<Animator>().enabled = true;
                    z.GetComponent<ZombieRush.Zombie.ZombieHealth>().Anim.SetSpeed(0f);
                }));
                foreach (var (label, act, wait) in new (string, System.Action<ZombieRush.Zombie.ZombieHealth>, float)[]
                {
                    ("Idle", h => h.Anim.SetSpeed(0f), 1.0f), ("Walk", h => h.Anim.SetSpeed(0.5f), 1.0f), ("Run", h => h.Anim.SetSpeed(1f), 1.0f),
                    ("Attack", h => { h.Anim.SetSpeed(0f); h.Anim.TriggerAttack(); }, 0.6f), ("Hit", h => h.Anim.TriggerHit(), 0.3f),
                    ("Die", h => h.Anim.TriggerDie(), 1.6f),
                })
                {
                    p.Add((wait, () => act(z.GetComponent<ZombieRush.Zombie.ZombieHealth>())));
                    p.Add((0.2f, () => { Side(z.transform, $"Yaku_{label}", 50f); Side(z.transform, $"Yaku_{label}_Front", 0f); LogZombie(z, $"Yaku_{label}"); }));
                }
                p.Add((0.1f, () => Object.Destroy(z)));
                return p;
            }

            if (mode == "runlook")
            {
                // The legs while running, as the player sees them: 8 third-person frames across one stride, then
                // 6 from the side, for the run (joystick 75%) and the sprint (full forward auto-sprints). No zombies.
                int rifle = System.Array.FindIndex(weapons.weapons, w => w != null && w.name.Contains("Rifle"));
                if (rifle < 0) rifle = weapons.weapons.Length - 1;
                p.Add((0.6f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    weapons.Unlock(weapons.weapons[rifle].data); weapons.SelectWeapon(rifle);
                }));
                foreach (var (label, dir) in new[] { ("Run", new Vector2(0f, 0.75f)), ("Sprint", new Vector2(0f, 1f)) })
                {
                    p.Add((0.3f, () => { MoveToOpenSpot(switcher.transform, true); ZombieRush.Core.GameInput.SetTouchMove(dir); }));
                    p.Add((1.2f, () => { }));
                    for (int k = 0; k < 8; k++) { int f = k; p.Add((0.085f, () => { Shot(cam, $"RunLook_{label}_TP{f}"); if (f == 0) LogBody(switcher.transform, $"RunLook_{label}"); })); }
                    for (int k = 0; k < 6; k++) { int f = k; p.Add((0.11f, () => Side(switcher.transform, $"RunLook_{label}_Side{f}", 90f))); }
                    p.Add((0.3f, () => ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero)));
                }
                return p;
            }

            if (mode == "strafe")
            {
                // A, then D, held for 3 s each: does the body keep facing forward the whole time?
                int rifle = System.Array.FindIndex(weapons.weapons, w => w != null && w.name.Contains("Rifle"));
                if (rifle < 0) rifle = weapons.weapons.Length - 1;
                p.Add((0.7f, () => { weapons.Unlock(weapons.weapons[rifle].data); weapons.SelectWeapon(rifle); }));
                foreach (var (label, dir) in new[] { ("A", new Vector2(-1f, 0f)), ("D", new Vector2(1f, 0f)) })
                {
                    p.Add((0.2f, () => { MoveToOpenSpot(switcher.transform); ZombieRush.Core.GameInput.SetTouchMove(dir); }));
                    foreach (float t in new[] { 0.3f, 0.7f, 1.0f, 1.0f })
                    {
                        float wait = t;
                        p.Add((wait, () => { string n = $"Play_Strafe{label}_{Time.time:0.0}s"; Shot(cam, n); LogBody(switcher.transform, n); }));
                    }
                    p.Add((0.3f, () => ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero)));
                }
                return p;
            }

            if (mode == "holddebug")
            {
                // Rifle, standing then running: the gun-hold layer, the hold weight and where the hands sit on the chest.
                p.Add((0.9f, () =>
                {
                    int gi = System.Array.FindIndex(weapons.weapons, w => w != null && w.name.Contains("Rifle"));
                    weapons.Unlock(weapons.weapons[gi].data); weapons.SelectWeapon(gi);
                    MoveToOpenSpot(switcher.transform);
                }));
                foreach (var (label, dir) in new[] { ("Stand", Vector2.zero), ("Run", new Vector2(0f, 0.75f)) })
                {
                    p.Add((1.2f, () => { MoveToOpenSpot(switcher.transform); ZombieRush.Core.GameInput.SetTouchMove(dir); }));
                    for (int k = 0; k < 3; k++)
                    {
                        string tag = $"{label}{k}";
                        p.Add((0.2f, () =>
                        {
                            var an = switcher.GetComponentsInChildren<Animator>().FirstOrDefault(a => a.isHuman);
                            var bgp = switcher.GetComponentInChildren<BodyGunPose>();
                            var rig = switcher.GetComponentInChildren<WeaponAimRig>();
                            int li = an.GetLayerIndex("RifleHold");
                            var ci = an.GetCurrentAnimatorClipInfo(li);
                            var st = an.GetCurrentAnimatorStateInfo(li);
                            var chest = an.GetBoneTransform(HumanBodyBones.UpperChest) ?? an.GetBoneTransform(HumanBodyBones.Chest);
                            System.Func<HumanBodyBones, string> rel = b => { var t = an.GetBoneTransform(b); var v = an.transform.InverseTransformPoint(t.position) - an.transform.InverseTransformPoint(chest.position); return $"({v.x:0.00},{v.y:0.00},{v.z:0.00})"; };
                            log.AppendLine($"  {tag}: layer w {an.GetLayerWeight(li):0.00} clips {string.Join("+", ci.Select(c => c.clip.name + ":" + c.weight.ToString("0.00")))} t {st.normalizedTime:0.00} | mix {bgp?.MixamoWeight:0.00} aiming {rig?.Aiming} hold {rig?.HoldWeight:0.00} | R hand {rel(HumanBodyBones.RightHand)} L hand {rel(HumanBodyBones.LeftHand)} R elbow {rel(HumanBodyBones.RightLowerArm)}");
                            Full(switcher.transform, "HoldDebug_" + tag, 30f);
                        }));
                    }
                    p.Add((0.2f, () => ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero)));
                }
                return p;
            }

            if (mode == "crouchhead")
            {
                // Third person, pistol: how much the head shakes (frame-to-frame change in its turn, in the body's
                // space) standing, crouched, crouch-walking and running; each once as the game runs it and once with
                // the aim rig's head look-at off, to tell the clip's motion from the look-at's. Side frames of each.
                Transform headB = null, chestB = null, root = null;
                var rots = new List<Quaternion>(); var chests = new List<Quaternion>(); var poss = new List<Vector3>();
                System.Action<ScriptableRenderContext, Camera> rec = (ctx, c) =>
                {
                    if (c != cam || headB == null || root == null) return;
                    rots.Add(Quaternion.Inverse(root.rotation) * headB.rotation);
                    chests.Add(Quaternion.Inverse(root.rotation) * chestB.rotation);
                    poss.Add(root.InverseTransformPoint(headB.position));
                };
                string Shake(List<Quaternion> q)
                {
                    if (q.Count < 8) return "-";
                    var s = q.Skip(q.Count / 5).ToList();
                    float jit = 0f, maxJ = 0f, turn = 0f; Vector3 last = Vector3.zero;
                    for (int k = 1; k < s.Count; k++)
                    {
                        (s[k] * Quaternion.Inverse(s[k - 1])).ToAngleAxis(out float ang, out Vector3 ax);
                        if (ang > 180f) ang -= 360f;
                        Vector3 w = ax * ang;
                        if (k > 1) { float j = (w - last).magnitude; jit += j; maxJ = Mathf.Max(maxJ, j); }
                        last = w;
                        turn = Mathf.Max(turn, Quaternion.Angle(s[0], s[k]));
                    }
                    return $"shake {jit / (s.Count - 2):0.00} deg/frame (max {maxJ:0.00}), swing up to {turn:0.0} deg";
                }
                ZombieRush.Data.WeaponHoldConfig holdCfg = null; float headW0 = 1f;
                p.Add((0.3f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    switcher.SetView(CharacterView.ThirdPerson);
                    int gi = System.Array.FindIndex(weapons.weapons, w => w != null && w.name.Contains("Pistol"));
                    if (gi >= 0) { weapons.Unlock(weapons.weapons[gi].data); weapons.SelectWeapon(gi); }
                    MoveToOpenSpot(switcher.transform);
                    RenderPipelineManager.beginCameraRendering += rec;
                }));
                foreach (bool lookOff in new[] { false, true })
                {
                    bool off = lookOff;
                    var states = new[] { ("Idle", Vector2.zero, false), ("Crouch", Vector2.zero, true), ("CrouchWalk", new Vector2(0f, 0.7f), true), ("Run", new Vector2(0f, 0.75f), false) };
                    foreach (var (label, dir, crouch) in states)
                    {
                        string lb = label + (off ? "_NoLook" : "");
                        p.Add((1.2f, () =>
                        {
                            var aim = Object.FindAnyObjectByType<WeaponAimRig>();
                            var an = aim.GetComponent<Animator>();
                            headB = an.GetBoneTransform(HumanBodyBones.Head); chestB = an.GetBoneTransform(HumanBodyBones.UpperChest) ?? an.GetBoneTransform(HumanBodyBones.Chest);
                            root = switcher.transform;
                            if (holdCfg == null) { holdCfg = aim.config; headW0 = holdCfg != null ? holdCfg.headWeight : 1f; }
                            if (holdCfg != null) holdCfg.headWeight = off ? 0f : headW0;
                            MoveToOpenSpot(switcher.transform);
                            if (ZombieRush.Core.GameInput.TouchCrouchActive != crouch) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Crouch);
                            ZombieRush.Core.GameInput.SetTouchMove(dir);
                        }));
                        p.Add((0.1f, () => { rots.Clear(); chests.Clear(); poss.Clear(); }));
                        if (!off)
                            for (int f = 0; f < 4; f++) { int ff = f; p.Add((0.18f, () => Full(switcher.transform, $"Crouch_{lb}_{ff}", 90f))); }
                        p.Add((off ? 2.0f : 1.3f, () =>
                        {
                            float hy = poss.Count > 8 ? (poss.Skip(poss.Count / 5).Max(v => v.y) - poss.Skip(poss.Count / 5).Min(v => v.y)) * 1000f : -1f;
                            var st = Object.FindAnyObjectByType<WeaponAimRig>().GetComponent<Animator>().GetCurrentAnimatorStateInfo(0);
                            log.AppendLine($"  {lb}: {poss.Count} frames, crouching {switcher.GetComponent<PlayerController>().IsCrouching}, head {Shake(rots)}, head bob {hy:0} mm; chest {Shake(chests)}");
                            ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero);
                        }));
                    }
                }
                p.Add((0.2f, () =>
                {
                    RenderPipelineManager.beginCameraRendering -= rec;
                    if (holdCfg != null) holdCfg.headWeight = headW0;   // the asset: put back as it was
                    if (ZombieRush.Core.GameInput.TouchCrouchActive) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Crouch);
                }));
                return p;
            }

            if (mode == "bodyacts")
            {
                // Third-person one-shot body clips per gun: reload, hit, a jump (air), then death at the end
                // (Docs/Look/Act_<gun>_<act>_<frame>.png), with the clip the Animator plays logged.
                p.Add((0.6f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                }));
                System.Action<string> shot = n =>
                {
                    Full(switcher.transform, n, 90f);
                    var ba = switcher.GetComponentInChildren<CharacterBodyAnimator>();
                    var an = ba != null ? ba.Animator : null;
                    if (an == null) return;
                    string Clips(int layer) => layer < 0 || layer >= an.layerCount ? "-" : string.Join("+", an.GetCurrentAnimatorClipInfo(layer).Where(c => c.weight > 0.05f).Select(c => c.clip.name));
                    log.AppendLine($"  {n}: ctrl {an.runtimeAnimatorController.name}, base {Clips(0)}, upper w{(an.layerCount > 1 ? an.GetLayerWeight(an.layerCount - 1) : 0f):0.00} {Clips(an.layerCount - 1)}");
                };
                foreach (string gunName in new[] { "Rifle", "Pistol" })
                {
                    string gn = gunName;
                    p.Add((0.9f, () =>
                    {
                        int gi = System.Array.FindIndex(weapons.weapons, w => w != null && w.name.Contains(gn));
                        if (gi < 0) { log.AppendLine($"  no {gn} in the loadout"); return; }
                        weapons.Unlock(weapons.weapons[gi].data); weapons.SelectWeapon(gi);
                        MoveToOpenSpot(switcher.transform);
                    }));
                    p.Add((1.2f, () => weapons.RefillAmmo()));
                    p.Add((0.1f, () => { var w = weapons.CurrentWeapon; w.TryUse(); w.TryReload(); }));
                    for (int k = 0; k < 4; k++) { int f = k; p.Add((0.45f, () => shot($"Act_{gn}_Reload_{f}"))); }
                    p.Add((1.5f, () => switcher.GetComponentInChildren<CharacterBodyAnimator>().PlayHit()));
                    for (int k = 0; k < 3; k++) { int f = k; p.Add((0.12f, () => shot($"Act_{gn}_Hit_{f}"))); }
                    p.Add((1.0f, () => ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Jump)));
                    p.Add((0.05f, () => ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Jump)));
                    for (int k = 0; k < 2; k++) { int f = k; p.Add((0.2f, () => shot($"Act_{gn}_Jump_{f}"))); }
                }
                p.Add((1.2f, () => { var gm2 = ZombieRush.Core.GameManager.Instance; if (gm2 != null) gm2.autoRestartDelay = 999f; switcher.GetComponent<PlayerHealth>().TakeDamage(99999f); }));
                for (int k = 0; k < 4; k++) { int f = k; p.Add((0.5f, () => shot($"Act_Pistol_Die_{f}"))); }
                return p;
            }

            if (mode == "hands")
            {
                // Third person, each gun: close-ups of both hands on the gun (Hands_<gun>_<state>_<view>.png) and the
                // game view itself (Hands_<gun>_<state>_Game.png), with where the camera sits logged.
                p.Add((0.6f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                    switcher.SetView(CharacterView.ThirdPerson);
                }));
                p.Add((25.0f, () => switcher.SetView(CharacterView.ThirdPerson)));   // past the loading screen and the intro
                void CamLog(string n)
                {
                    var c = Camera.main; if (c == null) return;
                    var an = switcher.GetComponentInChildren<Animator>();
                    var head = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
                    Vector3 local = switcher.transform.InverseTransformPoint(c.transform.position);
                    float hfov = 2f * Mathf.Atan(Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) * c.aspect) * Mathf.Rad2Deg;
                    log.AppendLine($"  {n}: camera from player feet (right {local.x:0.00}, up {local.y:0.00}, fwd {local.z:0.00}) m, " +
                                   $"{(head != null ? (c.transform.position - head.position).magnitude : 0f):0.00} m from head, pitch {Mathf.DeltaAngle(0f, c.transform.eulerAngles.x):0.0}, " +
                                   $"fov {c.fieldOfView:0.0} v / {hfov:0.0} h, aspect {c.aspect:0.00}");
                }
                for (int wi = 0; wi < weapons.weapons.Length; wi++)
                {
                    if (weapons.weapons[wi] == null) continue;
                    int gi = wi;
                    string gn = weapons.weapons[wi].name.Replace(" ", "");
                    p.Add((0.9f, () =>
                    {
                        weapons.Unlock(weapons.weapons[gi].data); weapons.SelectWeapon(gi);
                        MoveToOpenSpot(switcher.transform);
                    }));
                    foreach (var (label, dir, aim) in new[] { ("Stand", Vector2.zero, false), ("Run", new Vector2(0f, 0.75f), false), ("Aim", Vector2.zero, true) })
                    {
                        string name = $"Hands_{gn}_{label}";
                        p.Add((1.2f, () =>
                        {
                            MoveToOpenSpot(switcher.transform);
                            if (aim && !ZombieRush.Core.GameInput.TouchAimActive) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim);
                            ZombieRush.Core.GameInput.SetTouchMove(dir);
                        }));
                        p.Add((0.05f, () =>
                        {
                            GameShot(name + "_Game"); CamLog(name);
                            // the same moment from a test camera spot (not aiming): further back, a bit higher, ~90 deg wide
                            var main = Camera.main;
                            if (!aim && main != null && switcher.cameraPivot != null)
                            {
                                var go = new GameObject("CaptureAltCam");
                                try
                                {
                                    var alt = go.AddComponent<Camera>();
                                    alt.CopyFrom(main);
                                    alt.transform.position = switcher.cameraPivot.TransformPoint(new Vector3(0.6f, 0.35f, -2.6f));
                                    alt.transform.rotation = main.transform.rotation;
                                    alt.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(45f * Mathf.Deg2Rad) / Mathf.Max(1f, main.aspect)) * Mathf.Rad2Deg;
                                    Shot(alt, name + "_GameAlt", Mathf.RoundToInt(720 * Mathf.Max(1f, main.aspect)));
                                }
                                finally { Object.DestroyImmediate(go); }
                            }
                        }));
                        p.Add((0.05f, () => HandsShot(switcher.transform, name + "_Right", 70f)));
                        p.Add((0.02f, () => HandsShot(switcher.transform, name + "_Front", 15f)));
                        p.Add((0.02f, () => HandsShot(switcher.transform, name + "_Left", -60f)));
                        p.Add((0.3f, () =>
                        {
                            ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero);
                            if (ZombieRush.Core.GameInput.TouchAimActive) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim);
                        }));
                    }
                }
                return p;
            }

            if (mode == "poses")
            {
                // Third-person body poses with the pistol and the rifle: idle, walk, run, sprint, crouch, crouch walk,
                // aim and fire, full body from the side and from the front (Docs/Look/Pose_<gun>_<state>_<view>.png).
                p.Add((0.6f, () =>
                {
                    var wm = Object.FindAnyObjectByType<ZombieRush.Waves.WaveManager>(); if (wm != null) wm.enabled = false;
                    foreach (var z in Object.FindObjectsByType<ZombieRush.Zombie.ZombieHealth>()) Object.Destroy(z.gameObject);
                    var ph = switcher.GetComponent<PlayerHealth>(); if (ph != null) ph.enabled = false;
                }));
                p.Add((25.0f, () => { }));   // past the loading screen and the intro
                foreach (string gunName in new[] { "Pistol", "Rifle" })
                {
                    string gn = gunName;
                    p.Add((0.9f, () =>
                    {
                        int gi = System.Array.FindIndex(weapons.weapons, w => w != null && w.name.Contains(gn));
                        if (gi < 0) { log.AppendLine($"  no {gn} in the loadout"); return; }
                        weapons.Unlock(weapons.weapons[gi].data); weapons.SelectWeapon(gi);
                        MoveToOpenSpot(switcher.transform);
                    }));
                    var states = new[]
                    {
                        ("Idle", Vector2.zero, false, 0),
                        ("Walk", new Vector2(0f, 0.35f), false, 0),
                        ("Run", new Vector2(0f, 0.75f), false, 0),
                        ("Sprint", new Vector2(0f, 1f), false, 0),
                        ("Back", new Vector2(0f, -1f), false, 0),
                        ("Strafe", new Vector2(1f, 0f), false, 0),
                        ("Crouch", Vector2.zero, true, 0),
                        ("CrouchWalk", new Vector2(0f, 0.7f), true, 0),
                        ("Diag", new Vector2(0.7f, 0.7f), false, 0),
                        ("Fire", Vector2.zero, false, 2),
                    };
                    foreach (var (label, dir, crouch, act) in states)
                    {
                        string name = $"Pose_{gn}_{label}";
                        p.Add((1.3f, () =>
                        {
                            MoveToOpenSpot(switcher.transform);
                            weapons.RefillAmmo();
                            if (ZombieRush.Core.GameInput.TouchCrouchActive != crouch) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Crouch);
                            if (act == 1 && !ZombieRush.Core.GameInput.TouchAimActive) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim);
                            if (act == 2) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire);
                            ZombieRush.Core.GameInput.SetTouchMove(dir);
                        }));
                        p.Add((0.05f, () =>
                        {
                            Full(switcher.transform, name + "_Side", 90f);
                            var ba = switcher.GetComponentInChildren<CharacterBodyAnimator>();
                            var an = ba != null ? ba.Animator : null;
                            var ci = an != null ? an.GetCurrentAnimatorClipInfo(0) : null;
                            log.AppendLine($"  {name}: ctrl {(an != null && an.runtimeAnimatorController != null ? an.runtimeAnimatorController.name : "-")}, " +
                                           string.Join(", ", (ci ?? new AnimatorClipInfo[0]).Where(c => c.weight > 0.05f).Select(c => $"{c.clip.name} {c.weight:0.00}")));
                        }));
                        p.Add((0.15f, () => { Full(switcher.transform, name + "_Side2", 90f); }));
                        p.Add((0.05f, () => { Full(switcher.transform, name + "_Front", 30f); }));
                        p.Add((0.3f, () =>
                        {
                            ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero);
                            ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire);
                            if (ZombieRush.Core.GameInput.TouchAimActive) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Aim);
                        }));
                    }
                    p.Add((0.3f, () => { if (ZombieRush.Core.GameInput.TouchCrouchActive) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Crouch); }));
                }
                return p;
            }

            if (mode == "firemove")
            {
                // Rifle, then move in each direction with and without the trigger held; four quick
                // frames of each from the side to see the legs.
                int rifle = System.Array.FindIndex(weapons.weapons, w => w != null && w.name.Contains("Rifle"));
                if (rifle < 0) rifle = weapons.weapons.Length - 1;
                p.Add((0.7f, () => { weapons.Unlock(weapons.weapons[rifle].data); weapons.SelectWeapon(rifle); }));
                var moves = new[] { ("Fwd", new Vector2(0f, 1f)), ("Right", new Vector2(1f, 0f)), ("DiagFR", new Vector2(0.7f, 0.7f)), ("Back", new Vector2(0f, -1f)) };
                foreach (bool fire in new[] { false, true })
                    foreach (var (label, dir) in moves)
                    {
                        string name = $"Play_{(fire ? "Fire" : "Move")}_{label}";
                        p.Add((0.4f, () =>
                        {
                            MoveToOpenSpot(switcher.transform);
                            weapons.RefillAmmo();
                            ZombieRush.Core.GameInput.SetTouchMove(dir);
                            if (fire) ZombieRush.Core.GameInput.TouchPress(ZombieRush.Core.TouchAction.Fire);
                        }));
                        p.Add((0.2f, () => StartSlide(switcher.transform)));
                        for (int k = 0; k < 4; k++)
                        {
                            int f = k;
                            p.Add((0.12f, () => { Shot(cam, $"{name}_{f}"); LogBody(switcher.transform, $"{name}_{f}"); }));
                        }
                        p.Add((0.4f, () =>
                        {
                            StopSlide(name);
                            ZombieRush.Core.GameInput.TouchRelease(ZombieRush.Core.TouchAction.Fire);
                            ZombieRush.Core.GameInput.SetTouchMove(Vector2.zero);
                        }));
                    }
                return p;
            }

            p.Add((0.7f, () => Shot(cam, "Play_TPP_level")));
            p.Add((0.3f, () => SetPitch(player, -25f)));
            p.Add((0.7f, () => Shot(cam, "Play_TPP_up")));
            p.Add((0.3f, () => SetPitch(player, 30f)));
            p.Add((0.7f, () => Shot(cam, "Play_TPP_down")));
            p.Add((0.3f, () => SetPitch(player, 0f)));
            for (int i = weapons.weapons.Length - 1; i >= 0; i--) // rifle first
            {
                int idx = i;
                p.Add((0.7f, () => { weapons.Unlock(weapons.weapons[idx].data); weapons.SelectWeapon(idx); }));
                p.Add((0.7f, () => Shot(cam, "Play_TPP_gun" + idx)));
                p.Add((0.7f, () => Side(switcher.transform, "Play_Side_gun" + idx, 90f)));
                p.Add((0.7f, () => Side(switcher.transform, "Play_Front_gun" + idx, 35f)));
            }
            return p;
        }

        /// Moves the player to the nearby spot with the most free space around it, so the close-up
        /// cameras are not inside a wall.
        static Vector3 startPos;
        static bool haveStart;

        static void MoveToOpenSpot(Transform player) => MoveToOpenSpot(player, false);

        /// outsideBase: only spots well outside the safe base (zombies never go into the base).
        static void MoveToOpenSpot(Transform player, bool outsideBase)
        {
            if (!haveStart) { startPos = player.position; haveStart = true; }
            Vector3 centre = startPos; // the player's spawn, in the middle of the play area
            Vector3 best = player.position;
            float bestFree = -1f;
            int rings = outsideBase ? 20 : 8;
            for (int ring = 0; ring <= rings; ring++)
                for (int a = 0; a < 24; a++)
                {
                    Vector3 p = centre + Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward * (ring * 4f);
                    if (!Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var ground, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(ground.point.y - centre.y) > 1.5f || ground.normal.y < 0.97f) continue; // flat street level
                    if (outsideBase && ZombieRush.World.SafeBase.Instance != null && ZombieRush.World.SafeBase.Instance.Contains(ground.point, 8f)) continue;
                    float free = 0f;
                    for (float r = 0.5f; r <= 8f; r += 0.5f)
                    {
                        if (Physics.CheckSphere(ground.point + Vector3.up * (r + 0.25f), r, ~0, QueryTriggerInteraction.Ignore)) break;
                        free = r;
                    }
                    if (free > bestFree) { bestFree = free; best = ground.point; }
                }
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.position = best + Vector3.up * 0.05f;
            if (cc != null) cc.enabled = true;
            log.AppendLine($"Moved to open spot {best} ({bestFree:0.0} m clear).");
        }

        // ---- Performance: frame time and what the camera drew, over a few seconds of play ----
        static float perfStart; static int perfFrames, perfLast; static double perfTris, perfSkins, perfBatches; static int perfSamples;

        static void StartPerf()
        {
            perfStart = Time.realtimeSinceStartup; perfFrames = 0; perfLast = Time.frameCount;
            perfTris = perfSkins = perfBatches = 0; perfSamples = 0;
            EditorApplication.update += SamplePerf;
        }

        static void SamplePerf()
        {
            if (Time.frameCount == perfLast) return;
            perfFrames += Time.frameCount - perfLast; perfLast = Time.frameCount;
            perfTris += UnityStats.triangles; perfSkins += UnityStats.visibleSkinnedMeshes; perfBatches += UnityStats.drawCalls; perfSamples++;
        }

        static void StopPerf(string label)
        {
            EditorApplication.update -= SamplePerf;
            float secs = Time.realtimeSinceStartup - perfStart;
            int n = Mathf.Max(1, perfSamples);
            log.AppendLine($"  {label}: {perfFrames / Mathf.Max(0.01f, secs):0} fps ({secs * 1000f / Mathf.Max(1, perfFrames):0.0} ms/frame), " +
                           $"{perfTris / n / 1000:0}k triangles, {perfSkins / n:0} skinned meshes, {perfBatches / n:0} draw calls per frame.");
        }

        // ---- Foot slide: how fast the planted foot moves over the ground (0 = perfect) ----
        static bool sampling;
        static int lastFrame;
        static float lastTime;
        static Vector3 lastL, lastR;
        static float slideSum, bodySpeedSum; static int slideCount, ticks;
        static float lowFoot = 99f;
        static Animator sampleAnim;
        static CharacterController sampleCC;

        static void StartSlide(Transform player)
        {
            var cba = player.GetComponentInChildren<CharacterBodyAnimator>();
            sampleAnim = cba != null ? cba.Animator : player.GetComponentInChildren<Animator>();
            sampleCC = player.GetComponent<CharacterController>();
            slideSum = bodySpeedSum = 0f; slideCount = 0; ticks = 0; lowFoot = 99f; lastFrame = -1;
            sampling = sampleAnim != null;
            if (sampling) EditorApplication.update += SampleSlide;
        }

        // every frame of the run: time, both feet (world) and the body speed. A foot counts as planted only when it is
        // within PlantBand of its own lowest point in the run (a running gait has both feet in the air half the time,
        // so "the lower foot" is not a planted foot)
        static readonly List<(float t, Vector3 l, Vector3 r, float body)> slideFrames = new List<(float, Vector3, Vector3, float)>();
        const float PlantBand = 0.03f;

        static void SampleSlide()
        {
            if (!sampling || !EditorApplication.isPlaying || sampleAnim == null) return;
            if (Time.frameCount == lastFrame) return;
            ticks++;
            var l = sampleAnim.GetBoneTransform(HumanBodyBones.LeftFoot).position;
            var r = sampleAnim.GetBoneTransform(HumanBodyBones.RightFoot).position;
            float body = sampleCC != null ? new Vector3(sampleCC.velocity.x, 0f, sampleCC.velocity.z).magnitude : 0f;
            if (lastFrame < 0) slideFrames.Clear();
            slideFrames.Add((Time.time, l, r, body));
            lastFrame = Time.frameCount;
        }

        static void StopSlide(string name)
        {
            sampling = false;
            EditorApplication.update -= SampleSlide;
            float minL = float.MaxValue, minR = float.MaxValue;
            foreach (var f in slideFrames) { minL = Mathf.Min(minL, f.l.y); minR = Mathf.Min(minR, f.r.y); }
            float sum = 0f, bodySum = 0f; int n = 0;
            for (int i = 1; i < slideFrames.Count; i++)
            {
                var a0 = slideFrames[i - 1]; var a1 = slideFrames[i];
                float dt = a1.t - a0.t;
                if (dt <= 0f) continue;
                if (a1.l.y < minL + PlantBand && a0.l.y < minL + PlantBand) { var d = a1.l - a0.l; d.y = 0f; sum += d.magnitude / dt; bodySum += a1.body; n++; }
                if (a1.r.y < minR + PlantBand && a0.r.y < minR + PlantBand) { var d = a1.r - a0.r; d.y = 0f; sum += d.magnitude / dt; bodySum += a1.body; n++; }
            }
            log.AppendLine(n > 0
                ? $"  {name}: planted foot slides {sum / n:0.00} m/s while the body moves {bodySum / n:0.00} m/s ({n} planted foot-frames in {ticks} frames; planted = within {PlantBand * 100f:0} cm of its lowest)."
                : $"  {name}: no planted-foot frames ({ticks} frames sampled, animator {(sampleAnim != null ? "found" : "missing")}).");
            slideFrames.Clear();
        }

        static void SetPitch(PlayerController player, float pitch)
        {
            var f = typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            f.SetValue(player, pitch);
            player.cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        /// Notes what the body animator is doing (state, inputs), for the report.
        static void LogBody(Transform player, string name)
        {
            var body = player.GetComponentInChildren<CharacterBodyAnimator>();
            var cc = player.GetComponent<CharacterController>();
            if (body == null || body.Animator == null) return;
            var a = body.Animator;
            var s = a.GetCurrentAnimatorStateInfo(0);
            string state = s.IsName("Locomotion") ? "Locomotion" : s.IsName("Crouch") ? "Crouch" : s.IsName("Air") ? "Air" : s.IsName("Die") ? "Die" : "?";
            var clips = a.GetCurrentAnimatorClipInfo(0);
            string top = clips.Length > 0 ? string.Join("+", System.Linq.Enumerable.Select(clips, c => $"{c.clip.name}:{c.weight:0.00}")) : "-";
            string upper = "";
            if (a.layerCount > 1)
            {
                var uc = a.GetCurrentAnimatorClipInfo(1);
                upper = $" | upper w{a.GetLayerWeight(1):0.00} {(uc.Length > 0 ? uc[0].clip.name : "-")}";
            }
            log.AppendLine($"  {name}: state {state}, clips {top}{upper}, MoveX {a.GetFloat("MoveX"):0.00} MoveY {a.GetFloat("MoveY"):0.00} Grounded {a.GetBool("Grounded")} " +
                           $"cc.grounded {(cc != null && cc.isGrounded)} vel {(cc != null ? cc.velocity.magnitude : 0f):0.00} gameState {(ZombieRush.Core.GameManager.Instance != null ? ZombieRush.Core.GameManager.Instance.State.ToString() : "none")}" +
                           $" | facing: model {Yaw(player, a.transform.forward):0} deg, hips {(a.isHuman ? Yaw(player, a.GetBoneTransform(HumanBodyBones.Hips).rotation * Quaternion.Inverse(a.transform.rotation) * a.transform.forward) : 0f):0} deg, chest {(a.isHuman && a.GetBoneTransform(HumanBodyBones.UpperChest) != null ? Yaw(player, a.GetBoneTransform(HumanBodyBones.UpperChest).rotation * Quaternion.Inverse(a.transform.rotation) * a.transform.forward) : 0f):0} deg, move dir {(cc != null && cc.velocity.sqrMagnitude > 0.1f ? Yaw(player, cc.velocity) : 0f):0} deg");
        }

        /// Signed yaw of a world direction from the player's facing (+ = to the right).
        static float Yaw(Transform player, Vector3 dir)
        {
            dir.y = 0f;
            return dir.sqrMagnitude < 1e-6f ? 0f : Vector3.SignedAngle(Vector3.ProjectOnPlane(player.forward, Vector3.up), dir, Vector3.up);
        }

        static void LogZombie(GameObject z, string name)
        {
            var a = z != null ? z.GetComponentInChildren<Animator>() : null;
            if (a == null) { log.AppendLine($"  {name}: no animator"); return; }
            var clips = a.GetCurrentAnimatorClipInfo(0);
            var cc = z.GetComponent<CharacterController>();
            string vel = cc != null ? $"{new Vector3(cc.velocity.x, 0f, cc.velocity.z).magnitude:0.00}" : "-";
            log.AppendLine($"  {name}: clips {string.Join("+", System.Linq.Enumerable.Select(clips, c => $"{c.clip.name}:{c.weight:0.00}"))}, speed param {a.GetFloat("Speed"):0.00}, state speed x{a.GetCurrentAnimatorStateInfo(0).speed:0.00}, moving {vel} m/s");
        }

        /// Close shot of the body from the side (yaw 90 = from its right) at chest height.
        /// The whole body, feet to head, from `yaw` degrees round the player's facing.
        static void Full(Transform player, string name, float yaw)
        {
            var go = new GameObject("CaptureCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 30f;
                cam.nearClipPlane = 0.05f;
                Vector3 target = player.position + Vector3.up * 0.95f;
                Vector3 dir = Quaternion.Euler(0f, player.eulerAngles.y + yaw, 0f) * Vector3.forward;
                go.transform.position = target + dir * 4.2f + Vector3.up * 0.25f;
                go.transform.LookAt(target);
                Shot(cam, name);
                LogBody(player, name);
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// Close-up of the hands: aimed between the two hands, 0.7 m off at `yaw` from the body facing.
        static void HandsShot(Transform player, string name, float yaw)
        {
            var ba = player.GetComponentInChildren<CharacterBodyAnimator>();
            var an = ba != null ? ba.Animator : null;
            if (an == null || !an.isHuman) return;
            var go = new GameObject("CaptureCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 35f;
                cam.nearClipPlane = 0.02f;
                Vector3 target = (an.GetBoneTransform(HumanBodyBones.RightHand).position + an.GetBoneTransform(HumanBodyBones.LeftHand).position) * 0.5f;
                Vector3 dir = Quaternion.Euler(0f, player.eulerAngles.y + yaw, 0f) * Vector3.forward;
                go.transform.position = target + dir * 0.7f + Vector3.up * 0.12f;
                go.transform.LookAt(target);
                Shot(cam, name);
            }
            finally { Object.DestroyImmediate(go); }
        }

        static void Side(Transform player, string name, float yaw)
        {
            var go = new GameObject("CaptureCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 35f;
                cam.nearClipPlane = 0.05f;
                // Frame the whole body: aim at its middle, back off with its height.
                float h = 1.8f;
                var rs = player.GetComponentsInChildren<SkinnedMeshRenderer>();
                if (rs.Length > 0) { var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); h = Mathf.Clamp(bb.size.y, 1f, 4f); }
                Vector3 target = player.position + Vector3.up * (0.72f * h);
                Vector3 dir = Quaternion.Euler(0f, player.eulerAngles.y + yaw, 0f) * Vector3.forward;
                go.transform.position = target + dir * (1.35f * h) + Vector3.up * (0.08f * h);
                go.transform.LookAt(target);
                Shot(cam, name);
                LogBody(player, name);
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// First-person arms and the overlay camera, for checking the viewmodel: layers, which camera draws them, where they are.
        static string ViewmodelReport(PlayerViewSwitcher sw, Camera cam)
        {
            var sb = new StringBuilder();
            int layer = LayerMask.NameToLayer(ZombieRush.Player.FirstPersonViewmodel.LayerName);
            sb.Append($"layer {layer}, main draws it {(layer >= 0 && (cam.cullingMask & (1 << layer)) != 0)}");
            var stack = cam.GetUniversalAdditionalCameraData()?.cameraStack;
            if (stack != null) foreach (var o in stack) if (o != null) sb.Append($"; overlay '{o.name}' on {o.isActiveAndEnabled}, mask {o.cullingMask}, fov {o.fieldOfView:0}, {Vector3.Distance(o.transform.position, cam.transform.position) * 100:0} cm from main");
            if (sw.body != null && sw.body.firstPersonOnly != null)
                foreach (var r in sw.body.firstPersonOnly)
                    if (r != null)
                    {
                        sb.Append($"; arms '{r.name}' enabled {r.enabled}, active {r.gameObject.activeInHierarchy}, layer {r.gameObject.layer}, shadows {r.shadowCastingMode}, bounds centre {cam.transform.InverseTransformPoint(r.bounds.center).ToString("F2")} (camera space), size {r.bounds.size.ToString("F2")}");
                        if (r is SkinnedMeshRenderer smr)
                        {
                            var m = smr.sharedMesh;
                            int nullBones = smr.bones.Count(b => b == null);
                            sb.Append($", mesh '{(m != null ? m.name : "NONE")}' {(m != null ? m.vertexCount : 0)} verts {(m != null ? m.triangles.Length / 3 : 0)} tris, bindposes {(m != null ? m.bindposes.Length : 0)}, bones {smr.bones.Length} ({nullBones} missing), root '{(smr.rootBone != null ? smr.rootBone.name : "-")}', material '{(smr.sharedMaterial != null ? smr.sharedMaterial.name : "NONE")}'");
                            var anim = sw.GetComponentsInChildren<Animator>(true).FirstOrDefault(x => x.isHuman);
                            var rh = anim != null ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
                            if (rh != null) sb.Append($", right hand bone at {cam.transform.InverseTransformPoint(rh.position).ToString("F2")} (camera space), in arms' bones {System.Array.IndexOf(smr.bones, rh) >= 0}");
                            var baked = new Mesh(); smr.BakeMesh(baked, true);
                            var bb = new Bounds(); bool first = true;
                            var w2l = smr.transform.localToWorldMatrix;
                            foreach (var v in baked.vertices) { var wv = cam.transform.InverseTransformPoint(w2l.MultiplyPoint3x4(v)); if (first) { bb = new Bounds(wv, Vector3.zero); first = false; } else bb.Encapsulate(wv); }
                            sb.Append($", baked skin spans {bb.min.ToString("F2")}..{bb.max.ToString("F2")} (camera space)");
                            // where the triangles are (only vertices they use), and how big they are
                            var tris = baked.triangles; var bv = baked.vertices;
                            var tb = new Bounds(); bool tf = true; double area = 0; int big = 0;
                            for (int ti = 0; ti < tris.Length; ti += 3)
                            {
                                Vector3 a0 = cam.transform.InverseTransformPoint(w2l.MultiplyPoint3x4(bv[tris[ti]])), a1 = cam.transform.InverseTransformPoint(w2l.MultiplyPoint3x4(bv[tris[ti + 1]])), a2 = cam.transform.InverseTransformPoint(w2l.MultiplyPoint3x4(bv[tris[ti + 2]]));
                                foreach (var q in new[] { a0, a1, a2 }) { if (tf) { tb = new Bounds(q, Vector3.zero); tf = false; } else tb.Encapsulate(q); }
                                float ar = Vector3.Cross(a1 - a0, a2 - a0).magnitude * 0.5f; area += ar;
                                if ((a1 - a0).magnitude > 0.3f || (a2 - a0).magnitude > 0.3f) big++;
                            }
                            sb.Append($", triangles span {tb.min.ToString("F2")}..{tb.max.ToString("F2")}, area {area:0.000} m2, {big} with an edge over 30 cm");
                            Object.DestroyImmediate(baked);
                        }
                    }
            else sb.Append("; no firstPersonOnly renderers");
            return sb.ToString();
        }

        /// Overlay cameras stacked on `cam` (FirstPersonViewmodel: first-person arms and guns) can't render
        /// alone, so each is rendered for a moment as a normal camera, twice: over black and over white.
        /// Where the two match, the overlay covers the shot; where they differ, the shot shows through by
        /// that much (materials' alpha is not trusted: the body texture's alpha is not coverage, and muzzle
        /// flashes add light). That matches how the game draws the overlay on top.
        static void LayerOverlays(Camera cam, Texture2D tex)
        {
            var stack = cam.GetUniversalAdditionalCameraData()?.cameraStack;
            if (stack == null) return;
            foreach (var o in stack)
            {
                if (o == null || !o.isActiveAndEnabled) continue;
                var od = o.GetUniversalAdditionalCameraData();
                var oldType = od.renderType; var oldClear = o.clearFlags; var oldBg = o.backgroundColor; var oldPost = od.renderPostProcessing;
                try
                {
                    od.renderType = CameraRenderType.Base;
                    od.renderPostProcessing = false;
                    o.clearFlags = CameraClearFlags.SolidColor;
                    var overBlack = RenderOver(o, Color.black, tex.width, tex.height);
                    var overWhite = RenderOver(o, Color.white, tex.width, tex.height);
                    var a = tex.GetPixels32();
                    for (int i = 0; i < a.Length; i++)
                    {
                        Color32 k = overBlack[i], w = overWhite[i];
                        int see = Mathf.Max(w.r - k.r, Mathf.Max(w.g - k.g, w.b - k.b));   // 255 = background shows fully
                        see = Mathf.Clamp(see, 0, 255);
                        if (see >= 254) continue;
                        a[i].r = (byte)Mathf.Min(255, k.r + a[i].r * see / 255);
                        a[i].g = (byte)Mathf.Min(255, k.g + a[i].g * see / 255);
                        a[i].b = (byte)Mathf.Min(255, k.b + a[i].b * see / 255);
                    }
                    tex.SetPixels32(a); tex.Apply();
                }
                finally
                {
                    od.renderType = oldType; od.renderPostProcessing = oldPost; o.clearFlags = oldClear; o.backgroundColor = oldBg;
                }
            }
        }

        static Color32[] RenderOver(Camera o, Color background, int width, int height)
        {
            o.backgroundColor = background;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            try
            {
                var req = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(o, req)) RenderPipeline.SubmitRenderRequest(o, req);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var t = new Texture2D(width, height, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                t.Apply();
                RenderTexture.active = prev;
                var px = t.GetPixels32();
                Object.DestroyImmediate(t);
                return px;
            }
            finally { rt.Release(); Object.DestroyImmediate(rt); }
        }

        /// The game camera as the phone shows it (its own aspect, world only: no loading screen or HUD on top).
        static void GameShot(string name)
        {
            var cam = Camera.main;
            if (cam != null) Shot(cam, name, Mathf.RoundToInt(720 * Mathf.Max(1f, cam.aspect)));
        }

        static void Shot(Camera cam, string name, int width = 1280)
        {
            Directory.CreateDirectory(Folder);
            var rt = new RenderTexture(width, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var oldTarget = cam.targetTexture;
            try
            {
                var req = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
                else { cam.targetTexture = rt; cam.Render(); }
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                LayerOverlays(cam, tex);   // the first-person arms-and-gun camera draws on top in the game
                File.WriteAllBytes($"{Folder}/{name}.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                log.AppendLine(name);
                File.WriteAllText("Temp/ZR_PlayCapture.log", log.ToString() + "(running)");
            }
            finally
            {
                cam.targetTexture = oldTarget;
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }
    }
}
