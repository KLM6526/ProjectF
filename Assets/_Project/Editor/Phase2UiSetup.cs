using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static Phase1FxSetup;

// Phase 2 HUD pieces (skill bar, route popup, augment cards, team/status, ammo, result) and the
// connect/lobby menu. Called while the HUD is (re)built; see Phase1FxSetup.HudLayoutVersion.
static class Phase2UiSetup
{
    static readonly Color Panel = new(0f, 0f, 0f, 0.6f);

    public static void Extend(RectTransform root, Hud hud, Font font)
    {
        var so = new SerializedObject(hud);

        // Skill bar, bottom centre (shifted right of the player bars).
        var bar = Rect(root, "SkillBar", new Vector2(0.5f, 0f), new Vector2(80f, 90f), new Vector2(5 * 178 - 8, 110));
        for (int i = 0; i < 5; i++)
        {
            var slot = Rect(bar, $"Slot{i}", new Vector2(0f, 0.5f), new Vector2(i * 178, 0f), new Vector2(170, 110));
            Fill(slot, "Bg", Panel);
            var cd = Fill(slot, "Cooldown", new Color(0f, 0f, 0f, 0.65f));
            cd.anchorMax = new Vector2(1f, 0f);
            var name = Label(slot, "Name", font, 22, new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(164, 64));
            name.supportRichText = true;
            var rank = Label(slot, "Rank", font, 20, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(164, 28));
            rank.color = new Color(1f, 0.85f, 0.4f);
            var plus = Label(slot, "Plus", font, 34, new Vector2(1f, 1f), new Vector2(-4f, -2f), new Vector2(30, 34));
            plus.text = "+";
            plus.color = new Color(0.5f, 1f, 0.5f);
            Element(so, "slotNames", i, name);
            Element(so, "slotRanks", i, rank);
            Element(so, "slotCooldowns", i, cd);
            Element(so, "slotPlus", i, plus.gameObject);
        }
        Set(so, "pointsText", Label(root, "Points", font, 28, new Vector2(0.5f, 0f), new Vector2(80f, 206f), new Vector2(700, 40)));

        // Route popup, centre.
        var route = Rect(root, "RoutePanel", new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(960, 340));
        Fill(route, "Bg", Panel);
        Set(so, "routePanel", route.gameObject);
        Set(so, "routeTitle", Label(route, "Title", font, 36, new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(900, 50)));
        Set(so, "routeA", Card(route, "A", font, new Vector2(0f, 0.5f), new Vector2(24f, -20f), new Vector2(440, 250)));
        Set(so, "routeB", Card(route, "B", font, new Vector2(1f, 0.5f), new Vector2(-24f, -20f), new Vector2(440, 250)));

        // Augment cards, above the skill bar.
        var aug = Rect(root, "AugmentPanel", new Vector2(0.5f, 0f), new Vector2(0f, 260f), new Vector2(3 * 320 + 2 * 16, 330));
        Set(so, "augmentPanel", aug.gameObject);
        Set(so, "augmentTitle", Label(aug, "Title", font, 34, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(700, 44)));
        for (int i = 0; i < 3; i++)
            Element(so, "augmentCards", i, Card(aug, $"Card{i}", font, new Vector2(0f, 0f), new Vector2(i * 336, 0f), new Vector2(320, 280)));

        var ally = Label(root, "Allies", font, 26, new Vector2(0f, 1f), new Vector2(20f, -160f), new Vector2(460, 160));
        ally.alignment = TextAnchor.UpperLeft;
        ally.supportRichText = true;
        Set(so, "allyText", ally);
        Set(so, "statusText", Label(root, "Status", font, 36, new Vector2(0.5f, 0.3f), Vector2.zero, new Vector2(1000, 110)));
        var ammo = Label(root, "Ammo", font, 34, new Vector2(1f, 0f), new Vector2(-40f, 230f), new Vector2(460, 50));
        ammo.alignment = TextAnchor.MiddleRight;
        Set(so, "ammoText", ammo);

        var cross = Rect(root, "Crosshair", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 8));
        var dot = cross.gameObject.AddComponent<Image>();
        dot.color = new Color(1f, 1f, 1f, 0.9f);
        dot.raycastTarget = false;
        Set(so, "crosshair", cross.gameObject);

        var result = Rect(root, "Result", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720, 420));
        Fill(result, "Bg", new Color(0f, 0f, 0f, 0.75f));
        Set(so, "resultPanel", result.gameObject);
        Set(so, "resultText", Label(result, "Text", font, 48, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680, 380)));

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void BuildMenu(Font font)
    {
        var old = Object.FindAnyObjectByType<MenuUI>();
        if (old) Object.DestroyImmediate(old.gameObject);

        // Our own menu replaces FishNet's demo HUD buttons.
        var demo = Object.FindAnyObjectByType<FishNet.Example.NetworkHudCanvases>(FindObjectsInactive.Include);
        if (demo) demo.gameObject.SetActive(false);
        if (!Object.FindAnyObjectByType<EventSystem>())
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var canvasGo = new GameObject("Menu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)canvasGo.transform;
        var menu = canvasGo.AddComponent<MenuUI>();
        var so = new SerializedObject(menu);

        var connect = Rect(root, "Connect", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700, 420));
        Fill(connect, "Bg", Panel);
        Label(connect, "Title", font, 64, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(640, 90)).text = "PROJECT F";
        Set(so, "addressField", InputBox(connect, font, new Vector2(0f, 20f)));
        Set(so, "hostButton", Button(connect, "Host", "호스트", font, new Vector2(-150f, -110f)));
        Set(so, "joinButton", Button(connect, "Join", "IP로 참가", font, new Vector2(150f, -110f)));
        Set(so, "connectPanel", connect.gameObject);

        var lobby = Rect(root, "Lobby", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 760));
        Fill(lobby, "Bg", Panel);
        Label(lobby, "Title", font, 52, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(800, 70)).text = "로비";
        var info = Label(lobby, "Info", font, 30, new Vector2(0f, 1f), new Vector2(40f, -110f), new Vector2(460, 300));
        info.alignment = TextAnchor.UpperLeft;
        Set(so, "lobbyInfo", info);
        Set(so, "crystalsText", Label(lobby, "Crystals", font, 30, new Vector2(1f, 1f), new Vector2(-40f, -110f), new Vector2(320, 44)));
        var chars = so.FindProperty("characterButtons");
        // Roster grid, three columns in Roster.Keys order.
        chars.arraySize = Roster.Keys.Length;
        for (int i = 0; i < Roster.Keys.Length; i++)
            chars.GetArrayElementAtIndex(i).objectReferenceValue =
                Button(lobby, Roster.Keys[i], Roster.Labels[i], font, new Vector2(20f + i % 3 * 280f, 230f - i / 3 * 85f));
        Set(so, "startButton", Button(lobby, "Start", "시작", font, new Vector2(300f, -250f)));
        Set(so, "lobbyPanel", lobby.gameObject);
        Label(lobby, "Hint", font, 24, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(800, 36)).text = "Esc: 조작 설정";

        so.ApplyModifiedPropertiesWithoutUndo();
        BuildKeyBindings(root, font);
    }

    // Esc controls menu: one row per action (label, keyboard, gamepad, shared-key note).
    static void BuildKeyBindings(RectTransform root, Font font)
    {
        var panel = Rect(root, "Controls", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1160, 800));
        Fill(panel, "Bg", new Color(0f, 0f, 0f, 0.85f));
        var menu = panel.parent.gameObject.AddComponent<KeyBindingsMenu>();
        var so = new SerializedObject(menu);

        Label(panel, "Title", font, 44, new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(800, 60)).text = "조작 설정";
        var header = Rect(panel, "Header", new Vector2(0f, 1f), new Vector2(30f, -80f), new Vector2(1100, 36));
        HeaderCell(header, font, "기능", 0f, 300f);
        HeaderCell(header, font, "키보드", 310f, 250f);
        HeaderCell(header, font, "게임패드", 570f, 250f);
        HeaderCell(header, font, "공유 키", 830f, 260f);

        var list = Rect(panel, "List", new Vector2(0f, 1f), new Vector2(30f, -120f), new Vector2(1100, 600));
        var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 2f;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        var row = Rect(list, "Row", new Vector2(0f, 1f), Vector2.zero, new Vector2(1100, 38));
        var label = Label(row, "Label", font, 26, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300, 36));
        label.alignment = TextAnchor.MiddleLeft;
        RowButton(row, "Keyboard", font, 310f);
        RowButton(row, "Gamepad", font, 570f);
        var dupe = Label(row, "Dupe", font, 22, new Vector2(0f, 0.5f), new Vector2(830f, 0f), new Vector2(260, 36));
        dupe.alignment = TextAnchor.MiddleLeft;
        dupe.color = new Color(1f, 0.75f, 0.3f);

        var hint = Label(panel, "Hint", font, 28, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(900, 40));
        so.FindProperty("panel").objectReferenceValue = panel.gameObject;
        so.FindProperty("list").objectReferenceValue = list;
        so.FindProperty("rowTemplate").objectReferenceValue = row.gameObject;
        so.FindProperty("resetButton").objectReferenceValue = Button(panel, "Reset", "기본값", font, new Vector2(-150f, -350f));
        so.FindProperty("closeButton").objectReferenceValue = Button(panel, "Close", "닫기 (Esc)", font, new Vector2(150f, -350f));
        so.FindProperty("hint").objectReferenceValue = hint;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void HeaderCell(RectTransform parent, Font font, string text, float x, float width)
    {
        var t = Label(parent, text, font, 24, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(width, 34));
        t.text = text;
        t.alignment = TextAnchor.MiddleLeft;
        t.color = new Color(0.7f, 0.85f, 1f);
    }

    static void RowButton(RectTransform row, string name, Font font, float x)
    {
        var rt = Rect(row, name, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(250, 34));
        var img = rt.gameObject.AddComponent<Image>();
        img.color = new Color(0.2f, 0.28f, 0.38f, 0.95f);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        Label(rt, "Text", font, 24, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240, 32));
    }

    // ---------- helpers ----------

    static RectTransform Fill(RectTransform parent, string name, Color color)
    {
        var rt = Stretch(parent, name, Vector2.zero);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    static Text Card(RectTransform parent, string name, Font font, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var box = Rect(parent, name, anchor, pos, size);
        Fill(box, "Bg", new Color(0.1f, 0.12f, 0.16f, 0.9f));
        var t = Label(box, "Text", font, 26, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(24, 24));
        t.alignment = TextAnchor.UpperLeft;
        return t;
    }

    static Button Button(RectTransform parent, string name, string text, Font font, Vector2 pos)
    {
        var rt = Rect(parent, name, new Vector2(0.5f, 0.5f), pos, new Vector2(260, 70));
        var img = rt.gameObject.AddComponent<Image>();
        img.color = new Color(0.2f, 0.35f, 0.5f, 0.95f);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        Label(rt, "Text", font, 32, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(250, 64)).text = text;
        return b;
    }

    static InputField InputBox(RectTransform parent, Font font, Vector2 pos)
    {
        var rt = Rect(parent, "Address", new Vector2(0.5f, 0.5f), pos, new Vector2(560, 64));
        var img = rt.gameObject.AddComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0.9f);
        var field = rt.gameObject.AddComponent<InputField>();
        var text = Label(rt, "Text", font, 32, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540, 60));
        text.color = Color.black;
        text.supportRichText = false;
        text.raycastTarget = true;
        Object.DestroyImmediate(text.GetComponent<Outline>());
        var placeholder = Label(rt, "Placeholder", font, 32, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540, 60));
        placeholder.text = "IP 주소";
        placeholder.color = new Color(0f, 0f, 0f, 0.4f);
        Object.DestroyImmediate(placeholder.GetComponent<Outline>());
        field.textComponent = text;
        field.placeholder = placeholder;
        field.targetGraphic = img;
        return field;
    }

    static void Set(SerializedObject so, string field, Object value) =>
        so.FindProperty(field).objectReferenceValue = value;

    static void Element(SerializedObject so, string field, int index, Object value)
    {
        var arr = so.FindProperty(field);
        if (arr.arraySize <= index) arr.arraySize = index + 1;
        arr.GetArrayElementAtIndex(index).objectReferenceValue = value;
    }
}
