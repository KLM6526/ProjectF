using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// A pooled screen-space canvas for scaled arena overlays. All positions use a top-left origin.
sealed class GuardianOverlayCanvas
{
    static readonly Vector2 TopLeft = new(0, 1);
    readonly Canvas _canvas;
    readonly GraphicRaycaster _raycaster;
    readonly Font _font;
    readonly List<Image> _tiles = new();
    readonly List<Text> _labels = new();
    readonly List<Button> _buttons = new();
    RawImage _map;
    bool _mapUsed;
    int _tileCount, _labelCount, _buttonCount, _sibling;

    public GuardianOverlayCanvas(Font font)
    {
        _font = font;
        var go = new GameObject("가디언 전장 HUD", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        _canvas = go.GetComponent<Canvas>();
        _raycaster = go.GetComponent<GraphicRaycaster>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 5;
    }

    public void Begin(float scale)
    {
        _canvas.enabled = true;
        _canvas.scaleFactor = scale;
        _tileCount = _labelCount = _buttonCount = _sibling = 0;
        _mapUsed = false;
    }

    public void Hide() { _canvas.enabled = false; _raycaster.enabled = false; }
    public void Dispose() { if (_canvas) Object.Destroy(_canvas.gameObject); }

    T Take<T>(List<T> pool, ref int used, string name) where T : Graphic
    {
        if (used == pool.Count)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_canvas.transform, false);
            var item = go.AddComponent<T>();
            item.raycastTarget = false;
            pool.Add(item);
        }
        var graphic = pool[used++];
        graphic.enabled = true;
        return graphic;
    }

    void Place(RectTransform rt, float x, float y, float w, float h, float angle = 0)
    {
        if (rt.GetSiblingIndex() != _sibling) rt.SetSiblingIndex(_sibling);
        _sibling++;
        rt.anchorMin = rt.anchorMax = TopLeft;
        rt.pivot = Vector2.one * .5f;
        rt.anchoredPosition = new Vector2(x + w * .5f, -y - h * .5f);
        rt.sizeDelta = new Vector2(w, h);
        rt.localRotation = Quaternion.Euler(0, 0, -angle);
    }

    public void Box(float x, float y, float w, float h, Color color, float angle = 0)
    {
        var g = Take(_tiles, ref _tileCount, "Surface");
        g.color = color;
        Place(g.rectTransform, x, y, w, h, angle);
    }

    public void Text(float x, float y, float w, float h, string message, int size, Color color, TextAnchor align, float angle)
    {
        var t = Take(_labels, ref _labelCount, "Caption");
        t.font = _font; t.text = message; t.fontSize = size; t.alignment = align; t.color = color;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        Place(t.rectTransform, x, y, w, h, angle);
    }

    public void Map(Texture2D texture, Rect rect)
    {
        if (!_map)
        {
            var go = new GameObject("Navigation map", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(_canvas.transform, false);
            _map = go.GetComponent<RawImage>();
            _map.raycastTarget = false;
        }
        _mapUsed = _map.enabled = true;
        _map.texture = texture;
        Place(_map.rectTransform, rect.x, rect.y, rect.width, rect.height);
    }

    public void Button(string label, Rect rect, UnityAction click)
    {
        if (_buttons.Count == _buttonCount)
        {
            var go = new GameObject("Creature choice", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_canvas.transform, false);
            var b = go.GetComponent<Button>();
            var bg = go.GetComponent<Image>();
            bg.color = new Color(.13f, .30f, .34f);
            b.targetGraphic = bg;
            b.onClick.AddListener(click);
            var text = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(go.transform, false);
            text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            text.font = _font; text.fontSize = 16; text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            _buttons.Add(b);
        }
        var button = _buttons[_buttonCount++];
        button.gameObject.SetActive(true);
        button.GetComponentInChildren<Text>().text = label;
        Place((RectTransform)button.transform, rect.x, rect.y, rect.width, rect.height);
    }

    public void End()
    {
        _raycaster.enabled = _buttonCount > 0;
        if (_map && !_mapUsed) _map.enabled = false;
        for (int i = _tileCount; i < _tiles.Count; i++) _tiles[i].enabled = false;
        for (int i = _labelCount; i < _labels.Count; i++) _labels[i].enabled = false;
        for (int i = _buttonCount; i < _buttons.Count; i++) _buttons[i].gameObject.SetActive(false);
    }
}
