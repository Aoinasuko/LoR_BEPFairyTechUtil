using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class Coin_ScoreHud : MonoBehaviour
    {
        private static Coin_ScoreHud current;
        private static long scene = -1;
        private static readonly HashSet<long> revealed = new HashSet<long>();
        private static readonly List<Flight> flights = new List<Flight>();
        private static readonly Side player = new Side(), enemy = new Side();
        private static Sprite glow;
        private const float TravelSeconds = .53f;
        private const float ReturnSeconds = .34f;
        private const float ImpactSeconds = .30f;
        private const float PeakSeconds = .075f;
        private const float TrailSeconds = .19f;

        private BattleEmotionInfoManagerUI bar;
        private Canvas canvas;
        private RectTransform layer;
        private Counter playerCounter, enemyCounter;
        private Vector2 lastSize;
        private float unit;

        internal static bool IsResonanceImpactPending
        {
            get
            {
                if (current == null || !current.isActiveAndEnabled || current.canvas == null ||
                    !current.canvas.isActiveAndEnabled || scene != Coin_Scene.SceneId) return false;
                foreach (var flight in flights)
                    if (flight.Returning && flight.Result.Bonus > 0 && !flight.ImpactFinished && flight.ActiveReceiver() != null)
                        return true;
                return false;
            }
        }

        // Native combat resolves a whole page in advance. Advance the displayed
        // totals from the individual faces that have actually reached the gauge.
        private sealed class Side
        {
            internal int Positive, Heads, HeadsAtLastPlayback;
            internal long LastSpend;
            internal readonly Dictionary<long, int> LandedPoints = new Dictionary<long, int>();
            internal bool Visible;
            internal void Clear() { Positive = Heads = HeadsAtLastPlayback = 0; LastSpend = 0; LandedPoints.Clear(); Visible = false; }
        }

        private sealed class Flight
        {
            internal Side Side;
            internal int Points;
            internal Coin_Event Result;
            internal List<Coin_Flip> Receivers;
            internal bool Returning => Receivers != null;
            internal Vector2 Viewport;
            internal float Time;
            internal float NumberScale = 1f;
            internal bool Arrived, ImpactFinished;
            internal RectTransform Root;
            internal Coin_Trail Trail;
            internal Image Head;

            internal void Unbind()
            {
                if (Root != null) Destroy(Root.gameObject);
                Root = null;
                Trail = null;
                Head = null;
            }

            internal Coin_Flip ActiveReceiver()
            {
                if (Receivers != null)
                    foreach (var receiver in Receivers)
                        if (receiver != null && receiver.VisibleForImpact && ReferenceEquals(receiver.ShownEvent, Result)) return receiver;
                return null;
            }

            internal void ScaleNumbers(float scale)
            {
                NumberScale = scale;
                foreach (var receiver in Receivers)
                    if (receiver != null) receiver.SetImpactScale(Result, scale);
            }

            internal void Deliver()
            {
                if (Receivers == null) return;
                foreach (var receiver in Receivers)
                    if (receiver != null) receiver.OnResonanceArrival(Result);
            }
        }

        internal static void Reveal(Coin_Event result, RectTransform origin)
        {
            if (result == null || !result.Heads || origin == null) return;
            var receiver = result.Resonance ? origin.GetComponentInParent<Coin_Flip>() : null;
            if (result.Sequence <= 0 || result.SceneId != Coin_Scene.SceneId)
            {
                receiver?.OnResonanceArrival(result);
                return;
            }
            ResetIfNeeded();
            var side = result.Side == Faction.Player ? player : enemy;
            if (result.HeadsAfter <= side.HeadsAtLastPlayback || !revealed.Add(result.Sequence))
            {
                if (receiver != null)
                {
                    var pending = flights.Find(f => f.Returning && !f.ImpactFinished && ReferenceEquals(f.Result, result));
                    if (pending == null) receiver.OnResonanceArrival(result);
                    else
                    {
                        if (!pending.Receivers.Contains(receiver)) pending.Receivers.Add(receiver);
                        if (pending.Arrived)
                        {
                            receiver.OnResonanceArrival(result);
                            receiver.SetImpactScale(result, pending.NumberScale);
                        }
                    }
                }
                return;
            }
            side.Visible = true;
            if (result.Resonance)
            {
                side.Heads = Coin_Runtime.SaturatingAdd(side.Heads, 1);
                if (result.Sequence > side.LastSpend)
                {
                    side.LastSpend = result.Sequence;
                    side.Positive = 0;
                    // Concurrent mass-attack slots can reveal their tosses out of model order.
                    foreach (var landed in side.LandedPoints)
                        if (landed.Key > side.LastSpend) side.Positive = Coin_Runtime.SaturatingAdd(side.Positive, landed.Value);
                }
            }
            if (current != null) current.CounterFor(side).Show();
            // Resonance still counts this heads even if the gauge had nothing to spend.
            if (result.Resonance && result.Bonus <= 0) return;

            var flight = new Flight { Side = side, Result = result, Points = Math.Max(0, result.Printed), Viewport = ViewportOf(origin) };
            if (result.Resonance)
            {
                flight.Receivers = new List<Coin_Flip>();
                if (receiver != null) flight.Receivers.Add(receiver);
            }
            if (flight.Returning && (current == null || !current.isActiveAndEnabled || !current.canvas.isActiveAndEnabled))
                flight.Deliver();
            else flights.Add(flight);
        }

        private static Vector2 ViewportOf(RectTransform origin)
        {
            Vector2 point = RectTransformUtility.WorldToScreenPoint(RenderCamera(origin.GetComponentInParent<Canvas>()), origin.position);
            return new Vector2(point.x / Mathf.Max(1, Screen.width), point.y / Mathf.Max(1, Screen.height));
        }

        private static Camera RenderCamera(Canvas owner)
        {
            var root = owner != null ? owner.rootCanvas : null;
            return root != null && root.renderMode == RenderMode.ScreenSpaceOverlay
                ? null : (root != null ? root.worldCamera : null) ?? Camera.main;
        }

        private static void ResetIfNeeded()
        {
            if (scene == Coin_Scene.SceneId) return;
            scene = Coin_Scene.SceneId;
            foreach (var flight in flights)
            {
                if (flight.Returning) flight.ScaleNumbers(1f);
                flight.Unbind();
            }
            flights.Clear();
            revealed.Clear();
            player.Clear();
            enemy.Clear();
            if (current == null) return;
            current.playerCounter.Hide();
            current.enemyCounter.Hide();
        }

        // The stage enters this phase after the previous replay (including a
        // mass attack) ends and before it resolves the next action. Fast/skipped
        // replays may never draw a particular die. Reconcile only those missing
        // heads here. Each light already travelling still owns its own increment.
        [HarmonyPatch(typeof(StageController), "SetCurrentDiceActionPhase")]
        private static class Patch_AfterPlayback
        {
            private static void Prefix()
            {
                ResetIfNeeded();
                Reconcile(Faction.Player, player);
                Reconcile(Faction.Enemy, enemy);
            }
        }

        private static void Reconcile(Faction faction, Side side)
        {
            Coin_Scene.GetScore(faction, out int heads, out int positive);
            side.HeadsAtLastPlayback = heads;
            side.LastSpend = Coin_Scene.LastSpendSequence(faction);
            side.LandedPoints.Clear();
            long inFlightHeads = 0, inFlightPoints = 0;
            foreach (var flight in flights)
                if (flight.Side == side && !flight.Arrived && !flight.Returning)
                {
                    inFlightHeads++;
                    if (flight.Result.Sequence > side.LastSpend) inFlightPoints += flight.Points;
                }
            int completedHeads = (int)Math.Max(0L, heads - inFlightHeads);
            int completedPoints = (int)Math.Max(0L, positive - inFlightPoints);
            if (completedHeads == side.Heads && completedPoints == side.Positive) return;
            side.Positive = completedPoints;
            side.Heads = completedHeads;
            side.Visible = true;
            if (current != null) current.CounterFor(side).Show();
        }

        [HarmonyPatch(typeof(BattleEmotionInfoManagerUI), nameof(BattleEmotionInfoManagerUI.InitTeam))]
        private static class Patch_TeamGauge
        {
            private static void Postfix(BattleEmotionInfoManagerUI __instance)
            {
                var hud = __instance.GetComponent<Coin_ScoreHud>() ?? __instance.gameObject.AddComponent<Coin_ScoreHud>();
                hud.Bind(__instance);
            }
        }

        private void Bind(BattleEmotionInfoManagerUI manager)
        {
            bar = manager;
            if (current != this)
            {
                foreach (var flight in flights) flight.Unbind();
                if (current != null) current.layer.gameObject.SetActive(false);
            }
            if (layer == null)
            {
                canvas = bar.GetComponentInParent<Canvas>();
                layer = Rect("Coin scores", bar.transform);
                layer.anchorMin = Vector2.zero;
                layer.anchorMax = Vector2.one;
                layer.offsetMin = layer.offsetMax = Vector2.zero;
                playerCounter = new Counter(layer, player);
                enemyCounter = new Counter(layer, enemy);
            }
            current = this;
            ResetIfNeeded();
            layer.gameObject.SetActive(true);
            Layout();
            if (player.Visible) playerCounter.Show();
            if (enemy.Visible) enemyCounter.Show();
        }

        private void OnDestroy()
        {
            if (current != this) return;
            // Totals and pending reveals survive a replacement of the native HUD.
            FinishReturns();
            foreach (var flight in flights) flight.Unbind();
            current = null;
        }

        private void OnDisable() { if (current == this) FinishReturns(); }

        private static void FinishReturns()
        {
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                var flight = flights[i];
                if (!flight.Returning) continue;
                flight.Deliver();
                flight.ScaleNumbers(1f);
                flight.Unbind();
                flights.RemoveAt(i);
            }
        }

        private Counter CounterFor(Side side) => side == player ? playerCounter : enemyCounter;

        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static Image Picture(string name, Transform parent)
        {
            var image = Rect(name, parent).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private Vector2 ScreenToLayer(Vector2 point)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, point, RenderCamera(canvas), out var local);
            return local;
        }

        private void Layout()
        {
            lastSize = new Vector2(Screen.width, Screen.height);
            // The gauge has different canvas scales in windowed and wide-screen modes.
            unit = Vector2.Distance(ScreenToLayer(Vector2.zero), ScreenToLayer(Vector2.up * (Screen.height / 900f)));
            foreach (var faction in new[] { Faction.Player, Faction.Enemy })
            {
                var start = bar.GetSrcToDst(0, faction)[0];
                var end = bar.GetSrcToDst(4, faction)[1];
                Vector2 center = layer.InverseTransformPoint(Vector3.Lerp(start, end, .52f));
                var counter = faction == Faction.Player ? playerCounter : enemyCounter;
                counter.Root.localPosition = center + Vector2.down * (34f * unit);
                counter.Root.localScale = Vector3.one * unit;
            }
        }

        private void LateUpdate()
        {
            if (current != this) return;
            ResetIfNeeded();
            if (canvas == null || !canvas.isActiveAndEnabled) { FinishReturns(); return; }
            if (Time.timeScale <= 0f) return;
            if (!player.Visible && !enemy.Visible) return;
            if (lastSize.x != Screen.width || lastSize.y != Screen.height || unit <= 0) Layout();
            float dt = Time.unscaledDeltaTime;
            playerCounter.Animate(dt);
            enemyCounter.Animate(dt);
            for (int i = 0; i < flights.Count; i++)
            {
                var flight = flights[i];
                if (flight.Root == null) AttachLight(flight);
                flight.Time += dt;
                var counter = CounterFor(flight.Side);
                Vector2 start = ScreenToLayer(Vector2.Scale(flight.Viewport, lastSize));
                Vector2 end = counter.Root.localPosition;
                float travel = flight.Returning ? ReturnSeconds : TravelSeconds;
                if (flight.Returning)
                {
                    var receiver = flight.ActiveReceiver();
                    if (receiver == null && flight.Receivers.Count > 0)
                    {
                        flight.Deliver();
                        flight.ScaleNumbers(1f);
                        flight.Unbind();
                        flights.RemoveAt(i--);
                        continue;
                    }
                    if (receiver != null) flight.Viewport = ViewportOf(receiver.Anchor);
                    end = ScreenToLayer(Vector2.Scale(flight.Viewport, lastSize));
                    start = layer.InverseTransformPoint(counter.RedCenter);
                }
                float t = Mathf.Clamp01(flight.Time / travel);
                float tail = Mathf.Clamp01((flight.Time - TrailSeconds) / travel);
                float fade = 1f - Mathf.Clamp01((flight.Time - travel) / TrailSeconds);
                Vector2 bend = Vector2.Lerp(start, end, .46f);
                bend.y += Mathf.Min(Mathf.Abs(end.y - start.y) * .36f, 88f * unit);
                flight.Head.rectTransform.localPosition = flight.Trail.Trace(start, bend, end, tail, t, fade, unit * (flight.Returning ? 1.9f : 1f));
                flight.Head.rectTransform.sizeDelta = Vector2.one * ((flight.Returning ? 74f : 36f) * unit * (.55f + .45f * fade));
                flight.Head.color = new Color(1f, 1f, 1f, fade * fade);
                if (t >= 1f && !flight.Arrived)
                {
                    flight.Arrived = true;
                    if (flight.Returning)
                    {
                        flight.Deliver();
                        if (flight.Result.Bonus > 0 && flight.ActiveReceiver() != null)
                        {
                            // A long frame must still render the impact and enlarged final roll.
                            flight.Time = travel;
                            Keyword_EffectSound.Resonance.Play();
                        }
                        else flight.ImpactFinished = true;
                    }
                    else
                    {
                        var side = flight.Side;
                        side.Heads = Coin_Runtime.SaturatingAdd(side.Heads, 1);
                        if (flight.Result.Sequence > side.LastSpend)
                        {
                            side.Positive = Coin_Runtime.SaturatingAdd(side.Positive, flight.Points);
                            side.LandedPoints[flight.Result.Sequence] = flight.Points;
                        }
                        counter.Arrive();
                    }
                }
                if (flight.Returning && flight.Arrived && !flight.ImpactFinished)
                {
                    float age = flight.Time - travel;
                    float scale = Mathf.SmoothStep(1.65f, 1f, Mathf.InverseLerp(PeakSeconds, ImpactSeconds, age));
                    flight.ScaleNumbers(scale);
                    if (age < ImpactSeconds) continue;
                    flight.ImpactFinished = true;
                }
                if (fade > 0f) continue;
                flight.Unbind();
                flights.RemoveAt(i--);
            }
        }

        private void AttachLight(Flight flight)
        {
            if (glow == null) glow = MakeGlow();
            flight.Root = Rect("Coin light", layer);
            flight.Root.anchorMin = Vector2.zero;
            flight.Root.anchorMax = Vector2.one;
            flight.Root.offsetMin = flight.Root.offsetMax = Vector2.zero;
            flight.Root.SetAsFirstSibling();
            flight.Trail = flight.Root.gameObject.AddComponent<Coin_Trail>();
            flight.Trail.raycastTarget = false;
            flight.Head = Picture("Glow", flight.Root);
            flight.Head.sprite = glow;
        }

        private static Sprite MakeGlow()
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            Color gold = new Color32(255, 189, 37, 255);
            Color hot = new Color32(255, 251, 196, 255);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float radius = new Vector2(x + .5f - size / 2f, y + .5f - size / 2f).magnitude / (size / 2f);
                var color = Color.Lerp(hot, gold, Mathf.SmoothStep(0f, 1f, radius * 2.8f));
                color.a = Mathf.Pow(Mathf.Clamp01(1f - radius), 2.5f);
                pixels[y * size + x] = color;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f));
        }

        private sealed class Counter
        {
            internal readonly RectTransform Root;
            private readonly RectTransform numbers;
            private readonly Digits red, gold;
            private readonly Side side;
            private float bounce = 1f;
            private float redWidth;
            internal Vector3 RedCenter => red.Root.TransformPoint(Vector3.right * (redWidth * .5f));

            internal Counter(Transform parent, Side side)
            {
                this.side = side;
                Root = Rect(side == player ? "Librarian coin score" : "Guest coin score", parent);
                numbers = Rect("Roll numbers", Root);
                red = new Digits(numbers, 39f, new Color32(255, 72, 65, 255));
                gold = new Digits(numbers, 25f, new Color32(255, 222, 84, 255));
                Hide();
            }

            internal void Hide() { Root.gameObject.SetActive(false); bounce = 1f; }
            internal void Show() { Root.gameObject.SetActive(true); Paint(); }
            internal void Arrive() { Paint(); bounce = 0f; Animate(0f); }

            private void Paint()
            {
                float width = redWidth = red.Set(side.Positive);
                float small = gold.Set(side.Heads);
                float left = -(width + 4f + small) * .5f;
                red.Root.localPosition = new Vector3(left, 0f);
                gold.Root.localPosition = new Vector3(left + width + 4f, -4f);
            }

            internal void Animate(float dt)
            {
                if (!side.Visible) return;
                bounce = Mathf.Min(1f, bounce + dt / .27f);
                numbers.localScale = Vector3.one * (1f + .27f * (1f - bounce) * Mathf.Cos(bounce * Mathf.PI * 1.5f));
            }
        }

        private sealed class Digits
        {
            internal readonly RectTransform Root;
            private readonly List<Image> ink = new List<Image>(), outline = new List<Image>();
            private readonly float height;
            private readonly Color color;

            internal Digits(Transform parent, float height, Color color)
            {
                this.height = height;
                this.color = color;
                Root = Rect("Digits", parent);
            }

            internal float Set(int value)
            {
                string text = value.ToString(CultureInfo.InvariantCulture);
                var atlas = UISpriteDataManager.instance;
                float width = 0f;
                for (int i = 0; i < text.Length; i++)
                {
                    if (i == ink.Count)
                    {
                        outline.Add(Picture("Outline", Root));
                        ink.Add(Picture("Digit", Root));
                    }
                    int digit = text[i] - '0';
                    var face = atlas.BattleDice_NumberAutoSlice[digit];
                    var edge = atlas.BattleDice_numberAutoSliceBg[digit];
                    float scale = height / face.rect.height;
                    float advance = face.rect.width * scale;
                    Vector2 at = new Vector2(width + advance * .5f, 0f);
                    SetGlyph(outline[i], edge, scale, at, Color.black);
                    SetGlyph(ink[i], face, scale, at, color);
                    width += advance;
                }
                for (int i = text.Length; i < ink.Count; i++)
                {
                    ink[i].enabled = false;
                    outline[i].enabled = false;
                }
                return width;
            }

            private static void SetGlyph(Image image, Sprite sprite, float scale, Vector2 at, Color color)
            {
                image.enabled = true;
                image.sprite = sprite;
                image.color = color;
                image.rectTransform.sizeDelta = sprite.rect.size * scale;
                image.rectTransform.anchoredPosition = at;
            }
        }
    }
}
