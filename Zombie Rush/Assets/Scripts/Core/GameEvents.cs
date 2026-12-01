using System;
using UnityEngine;

namespace ZombieRush.Core
{
    /// Everything the HUD needs to draw the ammo readout in one payload.
    public struct AmmoInfo
    {
        public string WeaponName;
        public Sprite Icon;
        public int Magazine;
        public int MagazineSize;
        public int Reserve;
        public bool IsReloading;
        public float ReloadDuration; // seconds, so UI can animate a reload bar without polling the weapon
        public bool Unlimited;
    }

    /// Raised once per zombie death. The zombie decides its own drops; whoever
    /// owns coins/ammo listens, so zombies never reference player systems directly.
    public struct ZombieKilledInfo
    {
        public Vector3 Position;
        public int Coins;
        public int Ammo;
        /// The zombie's type name (ZombieConfigData.zombieName), for the kill feed.
        public string ZombieName;
        /// The killing shot hit the head.
        public bool Headshot;
    }

    /// Central event bus. UI and gameplay systems subscribe here instead of
    /// referencing each other directly. Subscribers must unsubscribe in
    /// OnDisable/OnDestroy because these are static and survive scene reloads.
    public static class GameEvents
    {
        // Player
        public static event Action<float, float> OnPlayerHealthChanged; // current, max
        public static event Action OnPlayerDied;
        public static event Action<AmmoInfo> OnAmmoChanged;
        public static event Action<int> OnCoinsChanged; // total coins
        public static event Action<float, float> OnPlayerArmorChanged; // current, max
        public static event Action<float, float> OnPlayerSlowed; // strength 0-1, seconds
        public static event Action<Vector3, float> OnPlayerHurtFrom;   // the local player was hurt by something at this spot, damage

        // Combat
        public static event Action OnEnemyHit;
        public static event Action OnHeadshot;   // the local player's shot hit a zombie's head
        public static event Action<ZombieKilledInfo> OnZombieKilled;

        // Waves
        public static event Action<int> OnWaveAnnounced;
        public static event Action<int> OnWaveStarted;
        public static event Action<int, float> OnWaveCompleted; // wave, breather seconds
        public static event Action<int> OnZombiesRemainingChanged;

        // Zone
        public static event Action<float, float, int> OnZoneChanged; // radius, max radius, wave after which it expands next (0 = full size)
        public static event Action<float> OnZoneExpanding;           // the wall starts moving out to this radius

        // Safe base
        public static event Action<bool> OnSafeBaseChanged; // local player is inside the base
        public static event Action OnBattleStarted;          // first time a player steps out of the base
        public static event Action<string, string> OnNotice; // short on-screen message: title, subtitle

        // Flow
        public static event Action<GameState> OnGameStateChanged;

        // Score and profile
        public static event Action<int, int> OnScoreChanged; // this run's score, this run's kills
        public static event Action OnTurretDeployed;         // the local player put a turret down

        public static void RaisePlayerHealthChanged(float current, float max) => OnPlayerHealthChanged?.Invoke(current, max);
        public static void RaisePlayerDied() => OnPlayerDied?.Invoke();
        public static void RaiseAmmoChanged(AmmoInfo info) => OnAmmoChanged?.Invoke(info);
        public static void RaiseCoinsChanged(int total) => OnCoinsChanged?.Invoke(total);
        public static void RaisePlayerArmorChanged(float current, float max) => OnPlayerArmorChanged?.Invoke(current, max);
        public static void RaisePlayerSlowed(float strength, float seconds) => OnPlayerSlowed?.Invoke(strength, seconds);
        public static void RaisePlayerHurtFrom(Vector3 source, float damage) => OnPlayerHurtFrom?.Invoke(source, damage);

        public static void RaiseEnemyHit() => OnEnemyHit?.Invoke();
        public static void RaiseHeadshot() => OnHeadshot?.Invoke();
        public static void RaiseZombieKilled(ZombieKilledInfo info) => OnZombieKilled?.Invoke(info);

        public static void RaiseWaveAnnounced(int wave) => OnWaveAnnounced?.Invoke(wave);
        public static void RaiseWaveStarted(int wave) => OnWaveStarted?.Invoke(wave);
        public static void RaiseWaveCompleted(int wave, float breather) => OnWaveCompleted?.Invoke(wave, breather);
        public static void RaiseZombiesRemainingChanged(int remaining) => OnZombiesRemainingChanged?.Invoke(remaining);

        public static void RaiseZoneChanged(float radius, float max, int nextExpandWave) => OnZoneChanged?.Invoke(radius, max, nextExpandWave);
        public static void RaiseZoneExpanding(float radius) => OnZoneExpanding?.Invoke(radius);

        public static void RaiseSafeBaseChanged(bool inside) => OnSafeBaseChanged?.Invoke(inside);
        public static void RaiseBattleStarted() => OnBattleStarted?.Invoke();
        public static void RaiseNotice(string title, string subtitle) => OnNotice?.Invoke(title, subtitle);

        public static void RaiseGameStateChanged(GameState state) => OnGameStateChanged?.Invoke(state);
        public static void RaiseScoreChanged(int score, int kills) => OnScoreChanged?.Invoke(score, kills);
        public static void RaiseTurretDeployed() => OnTurretDeployed?.Invoke();
    }
}
