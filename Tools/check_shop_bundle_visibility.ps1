#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path $PSScriptRoot -Parent
function Read-Method([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing method: $signature" }
    $position = $source.IndexOf('{', $start); $depth = 1
    while ($depth -gt 0) {
        $position++
        if ($source[$position] -eq '{') { $depth++ }
        if ($source[$position] -eq '}') { $depth-- }
    }
    $source.Substring($start, $position - $start + 1)
}
$tabs = Get-Content (Join-Path $taskRoot 'Assets/Scripts/UI/CosmeticShopTabs.cs') -Raw
$row = Get-Content (Join-Path $taskRoot 'Assets/Scripts/UI/NatureBundleShopCard.cs') -Raw
$tabMethods = @('public void Select(', 'private bool RefreshBundles(', 'private void Update(', 'private void OnEnable(') | ForEach-Object { Read-Method $tabs $_ }
$rowMethod = Read-Method $row 'public bool RefreshAvailability('
$harness = @'
using System;
class GameObject { public bool activeSelf = true; public void SetActive(bool value) { activeSelf = value; } }
struct Vector2 { public float x,y; public Vector2(float x,float y) { this.x=x;this.y=y; } }
class RectTransform {
 public GameObject gameObject = new GameObject();
 public Vector2 anchoredPosition, sizeDelta = new Vector2(896,420);
 public Rect rect = new Rect();
}
class Rect { public float height = 1400; }
class Image { public RectTransform transform = new RectTransform(); public GameObject gameObject => transform.gameObject; }
class Label { public RectTransform rectTransform = new RectTransform(); }
static class Mathf { public static int Clamp(int value,int min,int max) => Math.Max(min,Math.Min(max,value)); }
static class Time { public static float unscaledTime; }
class CosmeticBundle { public bool CanPurchase = true; }
static class ThemeCatalog { public enum Part { Conveyor,Casings,Background } }
class ThemeCustomizationMenu {
 public bool IsPending = false;
 public int Category = -1;
 public void ShowEmbedded(ThemeCatalog.Part part) { Category = (int)part; }
 public void HideEmbedded() { Category = -1; }
}
class NatureBundleShopCard {
 public CosmeticBundle bundle = new CosmeticBundle();
 public RectTransform transform = new RectTransform();
 public GameObject gameObject => transform.gameObject;
 private void Refresh() {}
ROW_METHOD
}
class CosmeticShopTabs {
 public int SelectedTab { get; private set; }
 public bool CanClose => !menu.IsPending;
 RectTransform card = new RectTransform(),resources = new RectTransform(),bundles = new RectTransform(),bundleContent = new RectTransform();
 NatureBundleShopCard[] bundleCards = { new NatureBundleShopCard(),new NatureBundleShopCard(),new NatureBundleShopCard() };
 float tabWidth = 960,nextBundleRefresh;
 ThemeCustomizationMenu menu = new ThemeCustomizationMenu();
 Image[] faces = {new Image(),new Image(),new Image(),new Image(),new Image()};
 Label[] labels = {new Label(),new Label(),new Label(),new Label(),new Label()};
 bool Attach() => true;
 void RefreshLabels() {}
 void RefreshGoldCounters() {}
TAB_METHODS
 static void Require(bool value,string message) { if(!value)throw new Exception(message); }
 public static void Run() {
  var tabs = new CosmeticShopTabs(); tabs.Select(1);
  Require(tabs.SelectedTab==1 && tabs.faces[1].gameObject.activeSelf && tabs.bundles.gameObject.activeSelf,"Available bundles tab did not open");
  tabs.bundleCards[0].bundle.CanPurchase=false;Time.unscaledTime=1;tabs.Update();
  Require(!tabs.bundleCards[0].gameObject.activeSelf && tabs.bundleCards[1].gameObject.activeSelf,"Unavailable row was not hidden");
  Require(tabs.bundleCards[1].transform.anchoredPosition.y==-218 && tabs.bundleCards[2].transform.anchoredPosition.y==-656 && tabs.bundleContent.sizeDelta.y==884,"Hidden row left a hole or stale scroll height");
  tabs.bundleCards[1].bundle.CanPurchase=false;tabs.bundleCards[2].bundle.CanPurchase=false;Time.unscaledTime=2;tabs.Update();
  Require(!tabs.faces[1].gameObject.activeSelf && tabs.SelectedTab==0 && tabs.resources.gameObject.activeSelf && !tabs.bundles.gameObject.activeSelf,"Last removed bundle did not hide the tab and select resources");
  Require(tabs.faces[0].transform.anchoredPosition.x==-336 && tabs.faces[2].transform.anchoredPosition.x==-112 && tabs.faces[4].transform.anchoredPosition.x==336,"Four remaining tabs did not fill the row");
  tabs.Select(1);Require(tabs.SelectedTab==0,"Programmatic selection reopened an empty tab");
  tabs.Select(4);Time.unscaledTime=3;tabs.Update();Require(tabs.SelectedTab==4 && tabs.menu.Category==2,"Hiding bundles changed background category mapping");
  tabs.bundleCards[0].bundle.CanPurchase=true;tabs.OnEnable();
  Require(tabs.bundleCards[0].gameObject.activeSelf && tabs.faces[1].gameObject.activeSelf,"Hidden cards/tab were not restored on reopening");
  Require(tabs.SelectedTab==4 && tabs.faces[0].transform.anchoredPosition.x < -350 && tabs.faces[4].transform.anchoredPosition.x > 350,"Returning bundles broke selection or five-tab layout");
  tabs.Select(1);Require(tabs.SelectedTab==1 && tabs.bundleContent.sizeDelta.y==446,"Restored bundle tab did not open");
  tabs.bundleCards[0].bundle.CanPurchase=false;tabs.OnEnable();Require(tabs.SelectedTab==0 && !tabs.faces[1].gameObject.activeSelf,"Reopening retained a now-empty bundle tab");
 }
}
public static class ShopBundleVisibilityChecks { public static void Run() { CosmeticShopTabs.Run(); } }
'@
Add-Type ($harness.Replace('ROW_METHOD', $rowMethod).Replace('TAB_METHODS', ($tabMethods -join "`n"))) -WarningAction SilentlyContinue
[ShopBundleVisibilityChecks]::Run()
'PASS: unavailable cards hidden without gaps; last bundle hides tab and selects resources; category mapping, reopening, and restoration of hidden cards remain correct.'
