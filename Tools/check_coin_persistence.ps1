#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path $PSScriptRoot -Parent
$source = Get-Content (Join-Path $taskRoot 'Assets/Scripts/Economy/CoinManager.cs') -Raw
$harness = @'
namespace UnityEngine {
 public sealed class SerializeField : System.Attribute {}
 public class MonoBehaviour { public object gameObject; protected void Destroy(object value) {} }
 public sealed class WaitUntil { public System.Func<bool> Ready; public WaitUntil(System.Func<bool> ready) { Ready = ready; } }
 public static class Mathf { public static int Max(int a, int b) => System.Math.Max(a, b); }
}
namespace MirraGames.SDK {}
public static class GameSdkReadiness { public static bool IsReady; }
public static class GameProgressStore {
 public static bool IsPreview;
 public static int Reads, Writes, Saves;
 public static readonly System.Collections.Generic.Dictionary<string,int> Cloud = new System.Collections.Generic.Dictionary<string,int>();
 public static readonly System.Collections.Generic.Dictionary<string,int> Local = new System.Collections.Generic.Dictionary<string,int>();
 static System.Collections.Generic.Dictionary<string,int> Store => GameSdkReadiness.IsReady || IsPreview ? Cloud : Local;
 public static bool HasKey(string key) { Reads++; return Store.ContainsKey(key); }
 public static int GetInt(string key) { Reads++; return Store.TryGetValue(key, out int value) ? value : 0; }
 public static void SetInt(string key, int value) { Writes++; Store[key] = value; }
 public static void Save() { Saves++; }
}
public static class ProgressSaveService { public static int CurrentLevelIndex => 0; }
public static class Analytic { public static void GoldChanged(string level, int coins) {} }
public class CoinSpawner {
 public static CoinSpawner Instance;
 public int coinCount = 5, SpawnCount;
 public event System.Action CoinReachedTarget;
 public void SpawnCoins() { SpawnCount++; }
 public void Arrive() { CoinReachedTarget?.Invoke(); }
}
public static class CoinPersistenceChecks {
 static void Require(bool value, string message) { if (!value) throw new System.InvalidOperationException(message); }
 static object Invoke(CoinManager manager, string name) => typeof(CoinManager).GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(manager, null);
 static void Reset() {
  CoinManager.instance = null; CoinSpawner.Instance = null; GameSdkReadiness.IsReady = false;
  GameProgressStore.IsPreview = false; GameProgressStore.Cloud.Clear(); GameProgressStore.Local.Clear();
  GameProgressStore.Reads = GameProgressStore.Writes = GameProgressStore.Saves = 0;
 }
 static CoinManager Create() { var manager = new CoinManager(); Invoke(manager, "Awake"); return manager; }
 static void Seed(int balance, int previous) { GameProgressStore.Cloud["Coins"] = balance; GameProgressStore.Cloud["CoinsInPreviosLevel"] = previous; }
 static void StartReady(CoinManager manager) {
  var startup = (System.Collections.IEnumerator)Invoke(manager, "Start");
  Require(startup.MoveNext() && ((UnityEngine.WaitUntil)startup.Current).Ready(), "Startup did not wait for SDK readiness");
  Require(!startup.MoveNext(), "Startup did not finish after readiness");
 }
 public static void Run() {
  Reset(); Seed(700, 700); GameProgressStore.Local["Coins"] = 12;
  var manager = Create(); var startup = (System.Collections.IEnumerator)Invoke(manager, "Start");
  Require(startup.MoveNext() && !((UnityEngine.WaitUntil)startup.Current).Ready(), "Startup continued before SDK readiness");
  Require(!manager.TryToSpendCoins(1) && GameProgressStore.Reads == 0 && GameProgressStore.Writes == 0, "Early startup read or modified fallback balance");
  GameSdkReadiness.IsReady = true; Require(!startup.MoveNext(), "Ready startup did not finish");
  Require(manager.Coins == 700 && GameProgressStore.Writes == 0, "Cloud balance was replaced by fallback/default balance");
  manager.AddCoinsOnBuy(100); Require(manager.TryToSpendCoins(50), "Loaded coins cannot be spent");
  Require(manager.Coins == 750 && GameProgressStore.Cloud["Coins"] == 750 && GameProgressStore.Local["Coins"] == 12, "Balance changes were not saved to cloud");
  CoinManager.instance = null; manager = Create(); Require(manager.Coins == 750, "Balance lost after manager recreation");

  Reset(); Seed(700, 700); manager = Create();
  manager.AddCoinsOnComplete(); manager.AddCoinsOnDoubleReward(); manager.AddCoinsOnBuy(1000);
  Require(GameProgressStore.Reads == 0 && GameProgressStore.Writes == 0, "Queued rewards touched storage before readiness");
  GameSdkReadiness.IsReady = true; StartReady(manager);
  Require(manager.Coins == 1850 && GameProgressStore.Cloud["Coins"] == 1850 && GameProgressStore.Cloud["CoinsInPreviosLevel"] == 1850, "Early rewards were lost or replaced cloud balance");
  manager.AddCoinsOnBuy(1); Require(manager.Coins == 1851, "Queued rewards applied more than once");

  Reset(); GameSdkReadiness.IsReady = true; manager = Create(); StartReady(manager);
  Require(manager.Coins == 0 && GameProgressStore.Writes == 0 && GameProgressStore.Saves == 0, "Missing balance caused a default save");
  manager.AddCoinsOnComplete(); Require(GameProgressStore.Cloud["Coins"] == 50, "First reward was not saved");

  Reset(); GameProgressStore.IsPreview = true; Seed(400, 400); manager = Create(); StartReady(manager);
  Require(manager.Coins == 400 && manager.TryToSpendCoins(100), "Preview profile now requires SDK initialization");

  Reset(); Seed(700, 650); GameSdkReadiness.IsReady = true; CoinSpawner.Instance = new CoinSpawner();
  manager = Create(); StartReady(manager);
  Require(manager.Coins == 650 && CoinSpawner.Instance.SpawnCount == 1 && GameProgressStore.Cloud["Coins"] == 700, "Animation changed persisted balance");
  CoinSpawner.Instance.Arrive();
  Require(manager.TryToSpendCoins(100) && manager.Coins == 600 && GameProgressStore.Cloud["Coins"] == 600, "Spending during animation lost pending coins");
  for (int i = 0; i < 5; i++) CoinSpawner.Instance.Arrive();
  Require(manager.Coins == 600 && GameProgressStore.Cloud["Coins"] == 600, "Late animation callbacks changed saved balance");
 }
}
'@
Add-Type ($source + "`n" + $harness)
[CoinPersistenceChecks]::Run()
'PASS: delayed SDK load preserves cloud balance; early rewards apply once; spending and reload persist; missing balances do not write defaults; preview and coin animation remain supported.'
