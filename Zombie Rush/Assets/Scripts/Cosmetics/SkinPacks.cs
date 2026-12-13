using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ZombieRush.Cosmetics
{
    /// Skin download packs: each theme's skin looks (GunSkinLook) sit on Unity Cloud Content Delivery, not in the install,
    /// so the game stays small. A pack is downloaded once from the SKINS shop and kept on the device (Addressables cache).
    /// At start the equipped skins' looks load from the cache; a gun shows its default look until its skin's look is in.
    public static class SkinPacks
    {
        public enum State { Unknown, Checking, NotDownloaded, Downloading, Ready, Failed }

        class Pack
        {
            public State state = State.Unknown;
            public long bytes;                       // still to download (0 once on the device)
            public AsyncOperationHandle download;
            public readonly List<Action<bool>> waiting = new List<Action<bool>>();
        }

        static readonly Dictionary<string, Pack> packs = new Dictionary<string, Pack>();
        static readonly Dictionary<string, GunSkinLook> looks = new Dictionary<string, GunSkinLook>();
        static readonly HashSet<string> loading = new HashSet<string>();

        /// A pack's state or size changed (its id).
        public static event Action<string> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { packs.Clear(); looks.Clear(); loading.Clear(); Changed = null; }

        /// At start: find which packs are already on the device and load the equipped skins' looks.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            GunSkins.Changed += _ => LoadEquipped();
            foreach (var s in GunSkinCatalog.Current.skins)
                if (s != null && GunSkins.Equipped(s.weaponKey) == s.id) Check(s.pack);
        }

        /// The loaded look of a skin, or null.
        public static GunSkinLook Look(string skinId) =>
            skinId != null && looks.TryGetValue(skinId, out var l) ? l : null;

        public static State StateOf(string packId) => string.IsNullOrEmpty(packId) ? State.Ready : Get(packId).state;

        /// Bytes still to download for a pack (known once Check has finished).
        public static long SizeOf(string packId) => string.IsNullOrEmpty(packId) ? 0 : Get(packId).bytes;

        /// Download progress 0..1 while a pack downloads.
        public static float Progress(string packId)
        {
            var p = Get(packId);
            if (p.state != State.Downloading || !p.download.IsValid()) return p.state == State.Ready ? 1f : 0f;
            return p.download.GetDownloadStatus().Percent;
        }

        /// Asks how much of a pack is still to download (0 = on the device already). Once per pack.
        public static void Check(string packId)
        {
            if (string.IsNullOrEmpty(packId)) return;
            var p = Get(packId);
            if (p.state != State.Unknown && p.state != State.Failed) return;
            p.state = State.Checking;
            var h = Addressables.GetDownloadSizeAsync(Label(packId));
            h.Completed += op =>
            {
                if (op.Status == AsyncOperationStatus.Succeeded)
                {
                    p.bytes = op.Result;
                    p.state = op.Result > 0 ? State.NotDownloaded : State.Ready;
                }
                else p.state = State.Failed;
                op.Release();
                if (p.state == State.Ready) LoadEquipped();
                Changed?.Invoke(packId);
            };
        }

        public static void CheckAll()
        {
            foreach (var pk in GunSkinCatalog.Current.packs) if (pk != null) Check(pk.id);
        }

        /// Downloads a pack; `done(true)` once it is on the device (at once when it already is).
        public static void Download(string packId, Action<bool> done = null)
        {
            if (string.IsNullOrEmpty(packId)) { done?.Invoke(true); return; }
            var p = Get(packId);
            if (p.state == State.Ready) { done?.Invoke(true); return; }
            if (done != null) p.waiting.Add(done);
            if (p.state == State.Downloading) return;
            p.state = State.Downloading;
            Changed?.Invoke(packId);
            p.download = Addressables.DownloadDependenciesAsync(Label(packId));
            p.download.Completed += op =>
            {
                bool ok = op.Status == AsyncOperationStatus.Succeeded;
                p.state = ok ? State.Ready : State.Failed;
                if (ok) p.bytes = 0;
                op.Release();
                if (ok) LoadEquipped();
                Changed?.Invoke(packId);
                var w = p.waiting.ToArray(); p.waiting.Clear();
                foreach (var cb in w) cb?.Invoke(ok);
            };
        }

        /// Loads (from the device) the looks of every equipped skin whose pack is downloaded.
        static void LoadEquipped()
        {
            foreach (var s in GunSkinCatalog.Current.skins)
                if (s != null && GunSkins.Equipped(s.weaponKey) == s.id && StateOf(s.pack) == State.Ready) Load(s);
        }

        static void Load(GunSkin s)
        {
            if (looks.ContainsKey(s.id) || !loading.Add(s.id)) return;
            var h = Addressables.LoadAssetAsync<GunSkinLook>(s.id);
            h.Completed += op =>
            {
                loading.Remove(s.id);
                if (op.Status != AsyncOperationStatus.Succeeded || op.Result == null)
                {
                    Debug.LogWarning($"Skin pack: look {s.id} did not load ({op.OperationException?.Message}).");
                    return;
                }
                looks[s.id] = op.Result;   // kept for the session: a look is a few materials
                GunSkins.RaiseChanged(s.weaponKey);   // guns wearing it put it on now
            };
        }

        static Pack Get(string id)
        {
            if (!packs.TryGetValue(id, out var p)) packs[id] = p = new Pack();
            return p;
        }

        static string Label(string packId) => GunSkinCatalog.Current.LabelOf(packId);
    }
}
