using System;
using UnityEngine;
using UnityEngine.UI;
using Logger = Firebot.Core.Logger;

namespace Firebot.UI;

/// <summary>
///     Christmas decoration for a <see cref="UiWindow" />: snow falling behind the content and a string of
///     twinkling lights along the bottom of the header. Only built while <see cref="UiTheme.Christmas" /> is on.
///     <para>
///         Plain images moved from the screens' own <c>Tick</c>, the same as everything else in the panel: no
///         injected MonoBehaviour, nothing on disk, nothing that takes clicks (every image has raycastTarget off).
///         The snow layer is the window's first child, so the header and the description box cover it and it only
///         shows through the see-through rows.
///     </para>
/// </summary>
internal sealed class Festive
{
    private const int FlakeCount = 46;
    private const float MinFlake = 4f;
    private const float MaxFlake = 10f;
    private const float BulbSize = 9f;
    private const float BulbSpacing = 34f;

    private readonly System.Random _random = new();
    private readonly RectTransform _snowLayer;
    private readonly RectTransform[] _flakes;
    private readonly Image[] _flakeImages;
    private readonly float[] _baseX, _y, _speed, _sway, _swaySpeed, _phase, _size;
    private Image[] _bulbs = Array.Empty<Image>();
    private float[] _bulbPhase = Array.Empty<float>();
    private float _time;
    private bool _seeded;

    private Festive(RectTransform snowLayer, Image[] flakes)
    {
        _snowLayer = snowLayer;
        _flakeImages = flakes;
        _flakes = new RectTransform[flakes.Length];
        for (var i = 0; i < flakes.Length; i++) _flakes[i] = flakes[i].rectTransform;
        _baseX = new float[flakes.Length];
        _y = new float[flakes.Length];
        _speed = new float[flakes.Length];
        _sway = new float[flakes.Length];
        _swaySpeed = new float[flakes.Length];
        _phase = new float[flakes.Length];
        _size = new float[flakes.Length];
    }

    /// <summary>
    ///     Builds the snow on <paramref name="window" />, underneath everything already there or added later.
    ///     Returns null if anything fails: the window must open even when the decoration cannot be built.
    /// </summary>
    public static Festive Attach(RectTransform window)
    {
        try
        {
            var layer = UiFactory.CreateNode("snow", window);
            layer.SetAsFirstSibling();
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = Vector2.zero;
            layer.offsetMax = Vector2.zero;
            layer.gameObject.AddComponent<RectMask2D>();

            var flakes = new Image[FlakeCount];
            for (var i = 0; i < flakes.Length; i++)
            {
                var flake = UiFactory.CreateImage($"flake{i}", layer, UiTheme.Snow, false, UiTheme.CircleSprite);
                var r = flake.rectTransform;
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.zero;
                r.pivot = new Vector2(0.5f, 0.5f);
                flakes[i] = flake;
            }

            return new Festive(layer, flakes);
        }
        catch (Exception e)
        {
            Logger.Warning($"[UI] Christmas decoration skipped: {e.GetType().Name} - {e.Message}");
            return null;
        }
    }

    /// <summary>
    ///     Hangs the string of lights along the header line. Call it after the header and content exist: as the
    ///     window's last children the bulbs draw in front of them.
    /// </summary>
    public void HangLights(RectTransform window, float width)
    {
        try
        {
            var count = Math.Max(2, (int)(width / BulbSpacing));
            var step = width / count;
            var bulbs = new Image[count];
            for (var i = 0; i < count; i++)
            {
                var bulb = UiFactory.CreateImage($"light{i}", window, UiTheme.LightBulbs[i % UiTheme.LightBulbs.Length],
                    false, UiTheme.CircleSprite);
                var r = bulb.rectTransform;
                r.anchorMin = new Vector2(0f, 1f);
                r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(BulbSize, BulbSize);
                // A gentle sag between every other bulb reads as a wire without drawing one.
                var sag = i % 2 == 0 ? 0f : 3f;
                r.anchoredPosition = new Vector2(step * (i + 0.5f), -UiTheme.HeaderHeight - 2f - sag);
                bulbs[i] = bulb;
            }

            _bulbs = bulbs;
            _bulbPhase = new float[count];
            for (var i = 0; i < count; i++) _bulbPhase[i] = Range(0f, 6.283f);
        }
        catch (Exception e)
        {
            Logger.Warning($"[UI] Christmas lights skipped: {e.GetType().Name} - {e.Message}");
        }
    }

    /// <summary>Moves the snow and twinkles the lights. Called every frame while the window is open.</summary>
    public void Tick()
    {
        try
        {
            if (_snowLayer == null) return;
            var rect = _snowLayer.rect;
            var w = rect.width;
            var h = rect.height;
            if (w <= 1f || h <= 1f) return;

            // unscaledDeltaTime: the game's own time scale must not freeze or speed up the decoration. Capped so
            // a long hitch does not drop every flake through the floor at once.
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _time += dt;

            if (!_seeded)
            {
                _seeded = true;
                for (var i = 0; i < _flakes.Length; i++) Respawn(i, w, Range(0f, h));
            }

            for (var i = 0; i < _flakes.Length; i++)
            {
                _y[i] -= _speed[i] * dt;
                if (_y[i] < -_size[i]) Respawn(i, w, h + _size[i]);
                var x = _baseX[i] + Mathf.Sin(_time * _swaySpeed[i] + _phase[i]) * _sway[i];
                _flakes[i].anchoredPosition = new Vector2(x, _y[i]);
            }

            for (var i = 0; i < _bulbs.Length; i++)
            {
                var c = UiTheme.LightBulbs[i % UiTheme.LightBulbs.Length];
                c.a = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(_time * 2.2f + _bulbPhase[i]));
                _bulbs[i].color = c;
            }
        }
        catch
        {
            // Decoration only: a destroyed object mid-scene-change must never break the screen's tick.
        }
    }

    private void Respawn(int i, float width, float y)
    {
        // Bigger flakes are nearer: they fall faster and are brighter, which gives the snow some depth.
        var depth = Range(0f, 1f);
        _size[i] = Mathf.Lerp(MinFlake, MaxFlake, depth);
        _speed[i] = Mathf.Lerp(28f, 70f, depth);
        _sway[i] = Range(6f, 22f);
        _swaySpeed[i] = Range(0.4f, 1.2f);
        _phase[i] = Range(0f, 6.283f);
        _baseX[i] = Range(0f, width);
        _y[i] = y;
        _flakes[i].sizeDelta = new Vector2(_size[i], _size[i]);
        var c = UiTheme.Snow;
        c.a = Mathf.Lerp(0.18f, 0.5f, depth);
        _flakeImages[i].color = c;
    }

    private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);
}
