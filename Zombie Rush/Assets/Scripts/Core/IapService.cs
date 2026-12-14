using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// Real-money purchases through Unity IAP 5 (Google Play Billing / App Store): the gem packs and Remove Ads from
    /// MonetizationConfig. A gem pack adds its gems to the Wallet when the store says it is paid; Remove Ads is kept as
    /// owned (StoreService). Every paid order is confirmed only after its content is granted, so a crash in between
    /// gives it again at the next start instead of losing it.
    /// In the editor Unity IAP answers with its own fake store, so the whole flow can be tried without paying.
    public static class IapService
    {
        public enum Status { Off, Connecting, Ready, Failed }

        public static Status State { get; private set; } = Status.Off;
        /// The store state or the product list changed.
        public static event Action Changed;

        static StoreController store;
        static readonly Dictionary<string, Product> products = new Dictionary<string, Product>();
        static readonly Dictionary<string, Action<bool>> waiting = new Dictionary<string, Action<bool>>();
        static readonly HashSet<string> granted = new HashSet<string>();   // transaction ids already granted this run

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            State = Status.Off; Changed = null; store = null;
            products.Clear(); waiting.Clear(); granted.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => Connect();

        /// Starts the store once (later calls do nothing while it is connecting or ready).
        public static async void Connect()
        {
            if (State == Status.Connecting || State == Status.Ready) return;
            State = Status.Connecting; Changed?.Invoke();
            try
            {
                await PlayerServices.EnsureSignedIn();          // Unity services first (IAP 5 needs them initialised)
                store = UnityIAPServices.StoreController();
                store.OnPurchasePending += OnPending;
                store.OnPurchaseConfirmed += OnConfirmed;
                store.OnPurchaseFailed += OnFailed;
                store.OnProductsFetched += OnProducts;
                store.OnProductsFetchFailed += f => { Debug.LogWarning($"[Zombie Rush] Store products failed: {f.FailureReason}"); State = Status.Failed; Changed?.Invoke(); };
                store.OnPurchasesFetched += OnPurchases;
                store.OnStoreConnected += () => Debug.Log("[Zombie Rush] Store connected.");
                store.OnPurchasesFetchFailed += f => Debug.LogWarning($"[Zombie Rush] Owned purchases not fetched: {f.message}");
                store.OnStoreDisconnected += d => { Debug.LogWarning($"[Zombie Rush] Store disconnected: {d.message}"); State = Status.Failed; Changed?.Invoke(); };
                await store.Connect();
                var cfg = MonetizationConfig.Current;
                var defs = new List<ProductDefinition>();
                foreach (var p in cfg.gemPacks)
                    if (!string.IsNullOrEmpty(p.productId)) defs.Add(new ProductDefinition(p.productId, ProductType.Consumable));
                if (!string.IsNullOrEmpty(cfg.removeAdsProductId))
                    defs.Add(new ProductDefinition(cfg.removeAdsProductId, ProductType.NonConsumable));
                if (!string.IsNullOrEmpty(cfg.starterProductId))
                    defs.Add(new ProductDefinition(cfg.starterProductId, ProductType.NonConsumable));
                store.FetchProducts(defs);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Zombie Rush] Store did not start: {e.Message}");
                State = Status.Failed; Changed?.Invoke();
            }
        }

        static void OnProducts(List<Product> list)
        {
            foreach (var p in list) products[p.definition.id] = p;
            State = Status.Ready; Changed?.Invoke();
            store.FetchPurchases();                             // owned Remove Ads, and orders left pending last time
        }

        static void OnPurchases(Orders orders)
        {
            foreach (var o in orders.ConfirmedOrders)
                foreach (var item in o.CartOrdered.Items())
                    if (item.Product.definition.type == ProductType.NonConsumable) StoreService.Grant(item.Product.definition.id);
            foreach (var o in orders.PendingOrders) OnPending(o);
        }

        /// The local price text of a product ("$4.99", "Rs 1,350.00"), or the config's fallback until the store answers.
        public static string Price(string productId, string fallback)
        {
            if (products.TryGetValue(productId ?? "", out var p) && p.metadata != null && !string.IsNullOrEmpty(p.metadata.localizedPriceString))
                return p.metadata.localizedPriceString;
            return fallback;
        }

        public static bool HasProduct(string productId) => products.ContainsKey(productId ?? "");

        /// Starts buying a product; `done` gets true once it is paid and granted, false if it failed or was cancelled.
        public static void Buy(string productId, Action<bool> done)
        {
            if (State != Status.Ready || !products.TryGetValue(productId ?? "", out var product))
            {
                Debug.LogWarning($"[Zombie Rush] Store not ready for {productId}.");
                done?.Invoke(false);
                if (State == Status.Failed) Connect();
                return;
            }
            waiting[productId] = done;
            store.PurchaseProduct(product);
        }

        static void OnPending(PendingOrder order)
        {
            string tx = order.Info?.TransactionID ?? "";
            foreach (var item in order.CartOrdered.Items())
            {
                string id = item.Product.definition.id;
                if (tx.Length == 0 || granted.Add(tx + id)) Grant(id);
                Finish(id, true);
            }
            store.ConfirmPurchase(order);
        }

        static void OnConfirmed(Order order) => Changed?.Invoke();

        static void OnFailed(FailedOrder order)
        {
            Debug.Log($"[Zombie Rush] Purchase not completed: {order.FailureReason} {order.Details}");
            foreach (var item in order.CartOrdered.Items()) Finish(item.Product.definition.id, false);
        }

        static void Grant(string productId)
        {
            var cfg = MonetizationConfig.Current;
            var pack = cfg.PackFor(productId);
            if (pack != null)
            {
                Wallet.AddGems(pack.gems);
                Debug.Log($"[Zombie Rush] Bought {pack.gems} gems ({productId}).");
            }
            else if (productId == cfg.starterProductId)          // starter pack: gems, a skin and a portrait, once
            {
                if (!StoreService.IsOwned(productId))
                {
                    Wallet.AddGems(cfg.starterGems);
                    ZombieRush.Cosmetics.GunSkins.Grant(cfg.starterSkin);
                    AvatarShop.Grant(cfg.starterAvatar);
                }
                StoreService.Grant(productId);
            }
            else StoreService.Grant(productId);                 // Remove Ads and any other one-time unlock
        }

        static void Finish(string productId, bool ok)
        {
            if (waiting.TryGetValue(productId, out var done)) { waiting.Remove(productId); done?.Invoke(ok); }
        }

        /// App Store asks for a Restore button: fetching purchases again grants every owned one-time unlock.
        public static void Restore()
        {
            if (State == Status.Ready) store.FetchPurchases();
            else Connect();
        }
    }
}
