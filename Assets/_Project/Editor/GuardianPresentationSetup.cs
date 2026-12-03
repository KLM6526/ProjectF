using FishNet.Managing;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Phase1FxSetup;

public static class GuardianPresentationSetup
{
    static readonly Color Panel = new(.035f, .065f, .094f, .97f), Card = new(.12f, .20f, .26f),
        Teal = new(.18f, .82f, .83f), Gold = new(.97f, .76f, .41f), Pale = new(.75f, .87f, .89f);
    const string Audio = "Assets/_Project/Art/Audio/GuardianArena/";

    public static void ApplyFoundryCover()
    {
        var art = AssetDatabase.LoadAssetAtPath<Texture2D>(TempestFoundryBuild.Art + "/Arach at the Foundry.png");
        if (!art) return;
        var menu = Object.FindAnyObjectByType<MenuUI>();
        foreach (var panel in new[] { "Connect", "Lobby" })
        {
            var parent = menu.transform.Find(panel);
            var plate = parent.Find("Key art").GetComponent<RawImage>();
            plate.texture = art;
            plate.color = panel == "Connect" ? Color.white : new Color(.67f, .76f, .83f);
            plate.GetComponent<AspectRatioFitter>().aspectRatio = (float)art.width / art.height;
        }
    }

    public static void Install(MenuUI menu)
    {
        var net = Object.FindAnyObjectByType<NetworkManager>();
        var netData = new SerializedObject(net);
        netData.FindProperty("_dontDestroyOnLoad").boolValue = false;
        netData.ApplyModifiedPropertiesWithoutUndo();

        var fx = Object.FindAnyObjectByType<Fx>();
        var sound = fx.gameObject.AddComponent<GuardianSoundscape>();
        AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + name + ".wav")
            ?? throw new System.IO.FileNotFoundException("Guardian audio cue " + name);
        sound.title = Clip("BGM_Three_Gates");
        sound.capture = Clip("SFX_Arena_Capture");
        sound.lost = Clip("SFX_Arena_Lost");
        sound.assault = Clip("SFX_Arena_Assault");
        sound.defend = Clip("SFX_Arena_Defend");
        sound.victory = Clip("SFX_Arena_Victory");
        sound.defeat = Clip("SFX_Arena_Defeat");
        sound.armorBreak = Clip("SFX_Arena_Break");
        sound.wind = Clip("SFX_Arena_WindLift");
        sound.wardenRise = Clip("SFX_Arena_WardenRise");
        sound.wardenQuake = Clip("SFX_Arena_WardenQuake");
        sound.wardenFall = Clip("SFX_Arena_WardenFall");
        sound.regroup = Clip("SFX_Arena_Regroup");
        sound.raidCall = Clip("SFX_Arena_RaidCall");

        var front = menu.gameObject.AddComponent<GuardianFrontEnd>();
        var data = new SerializedObject(menu);
        T Ref<T>(string key) where T : Object => (T)data.FindProperty(key).objectReferenceValue;
        var connect = Ref<GameObject>("connectPanel").GetComponent<RectTransform>();
        var lobby = Ref<GameObject>("lobbyPanel").GetComponent<RectTransform>();
        var font = Ref<Text>("lobbyInfo").font;
        front.titleGroup = connect.gameObject.AddComponent<CanvasGroup>();
        front.lobbyGroup = lobby.gameObject.AddComponent<CanvasGroup>();
        var keyArt = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Maps/Arena/CON_Arena_01.png");
        Backdrop(connect, keyArt);
        Backdrop(lobby, keyArt);

        Slab(connect, "Map brief", -300, 0, 740, 760, Panel);
        Slab(connect, "Accent", -634, 272, 4, 90, Teal);
        var title = connect.Find("Title").GetComponent<Text>();
        Place(title.rectTransform, -300, 283, 620, 84);
        Type(title, "PROJECT F", 80, Color.white, TextAnchor.MiddleLeft);
        Copy(connect, font, "가디언 팀전", -300, 198, 620, 54, 44, Gold);
        Copy(connect, font, "플레이어 1명 + AI 4명   vs   AI 5명", -300, 148, 620, 46, 26, Pale);
        front.mapName = Copy(connect, font, "폭풍 주조소", -300, 62, 620, 62, 45, Color.white);
        front.mapDetail = Copy(connect, font, "", -300, -11, 620, 110, 27, Pale);
        front.foundryButton = NewButton(connect, font, "Foundry", "폭풍 주조소", -457, -116, 296, 61, Card);
        front.ruinsButton = NewButton(connect, font, "Ruins", "삼문 유적", -142, -116, 296, 61, Card);
        var host = Ref<Button>("hostButton");
        StyleButton(host, "영웅 선택", -300, -212, 610, 76, Teal, true);
        front.settingsButton = NewButton(connect, font, "Settings", "설정", -456, -307, 297, 54, Card);
        front.quitButton = NewButton(connect, font, "Quit", "게임 종료", -143, -307, 297, 54, Card);

        Slab(lobby, "Roster brief", 0, 0, 1390, 800, Panel);
        var lobbyTitle = lobby.Find("Title").GetComponent<Text>();
        Place(lobbyTitle.rectTransform, -356, 305, 580, 84);
        Type(lobbyTitle, "영웅 선택", 65, Color.white, TextAnchor.MiddleLeft);
        var info = Ref<Text>("lobbyInfo");
        Place(info.rectTransform, -365, 199, 562, 88);
        Type(info, "", 28, Pale, TextAnchor.MiddleLeft);
        Slab(lobby, "Accent", -639, 71, 7, 42, Teal);
        front.heroTitle = Copy(lobby, font, "영웅 준비 중", -353, 72, 538, 53, 39, Gold);
        front.selectedPortrait = Portrait(lobby, "Selected portrait", -550, -85, 194);
        front.heroKit = Copy(lobby, font, "", -294, -86, 294, 240, 23, Color.white);
        var roster = data.FindProperty("characterButtons");
        int inheritedCount = roster.arraySize;
        roster.arraySize = Roster.Keys.Length;
        front.rosterKits = new KitDef[roster.arraySize];
        front.rosterPortraits = new Image[roster.arraySize];
        for (int i = 0; i < roster.arraySize; i++)
        {
            var entry = roster.GetArrayElementAtIndex(i);
            var b = i < inheritedCount ? (Button)entry.objectReferenceValue :
                NewButton(lobby, font, Roster.Keys[i], Roster.Labels[i], 0, 0, 181, 77, Card);
            entry.objectReferenceValue = b;
            StyleButton(b, Roster.Labels[i], -45 + i % 4 * 194, 179 - i / 4 * 104, 183, 83, Card);
            front.rosterKits[i] = AssetDatabase.LoadAssetAtPath<KitDef>($"Assets/_Project/Tuning/Kit{Roster.Keys[i]}.asset");
            var kit = front.rosterKits[i];
            string key = Roster.Keys[i];
            kit.turnaround = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/_Project/Art/Characters/{key}/CON_{key}_Turnaround.png");
            for (int j = 0; j < kit.skills.Length; j++)
            {
                string icon = $"Assets/_Project/Art/UI/ArenaSkills/{Roster.Keys[i]}_{(SkillSlot)j}.png";
                kit.skills[j].icon = AssetDatabase.LoadAssetAtPath<Sprite>(icon)
                    ?? throw new System.IO.FileNotFoundException(icon);
            }
            EditorUtility.SetDirty(kit);
            front.rosterPortraits[i] = Portrait(b.transform, "Portrait", -63, 0, 51);
            var name = b.GetComponentInChildren<Text>(true);
            Place(name.rectTransform, 25, 0, 124, 69);
            name.resizeTextForBestFit = true; name.resizeTextMinSize = 16; name.resizeTextMaxSize = 22;
            name.fontSize = 22;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        Copy(lobby, font, "출전 영웅", 247, 282, 708, 57, 34, Pale);
        StyleButton(Ref<Button>("startButton"), "전장 진입", 415, -294, 431, 78, Teal, true);
        front.leaveLobby = NewButton(lobby, font, "LeaveLobby", "전장 다시 선택", -515, -294, 250, 69, Card);
        front.openBuild = NewButton(lobby, font, "Build", "스킬 구성", -104, -294, 490, 69, Card);
        front.buildLabel = front.openBuild.GetComponentInChildren<Text>(true);
        lobby.Find("Hint").gameObject.SetActive(false);

        var settings = menu.transform.Find("Controls");
        ((RectTransform)settings).sizeDelta = new Vector2(1160, 922);
        BuildLoadout(front, menu.transform, font, settings.GetSiblingIndex());
        settings.Find("Bg").GetComponent<Image>().color = Panel;
        settings.Find("Bg").GetComponent<Image>().raycastTarget = true;
        settings.Find("Title").GetComponent<Text>().text = "조작 및 소리";
        var keys = new SerializedObject(menu.GetComponent<KeyBindingsMenu>());
        var reset = (Button)keys.FindProperty("resetButton").objectReferenceValue;
        var close = (Button)keys.FindProperty("closeButton").objectReferenceValue;
        var rebindHint = (Text)keys.FindProperty("hint").objectReferenceValue;
        Place(rebindHint.rectTransform, 0, -337, 900, 40);
        StyleButton(reset, "조작 초기화", 222, -405, 204, 59, Card);
        StyleButton(close, "닫기", 446, -405, 204, 59, Teal, true);
        front.musicButton = NewButton(settings, font, "Music", "음악", -446, -405, 204, 59, Card);
        front.soundButton = NewButton(settings, font, "Effects", "효과음", -222, -405, 204, 59, Card);
        front.leaveSession = NewButton(settings, font, "Return", "메인 메뉴", 0, -405, 204, 59, Card);
        front.musicValue = front.musicButton.GetComponentInChildren<Text>(true);
        front.soundValue = front.soundButton.GetComponentInChildren<Text>(true);
        front.leaveLabel = front.leaveSession.GetComponentInChildren<Text>(true);

        var hud = Object.FindAnyObjectByType<Hud>().transform;
        hud.Find("Level").gameObject.SetActive(false);
        hud.Find("XP").gameObject.SetActive(false);
        var banner = hud.Find("Banner").GetComponent<Text>();
        banner.fontSize = 43;
        banner.color = Gold;
        var hudData = new SerializedObject(hud.GetComponent<Hud>());
        hudData.FindProperty("guardianHealth").objectReferenceValue =
            Label(hud.Find("PlayerHP"), "Health value", font, 22, Vector2.one * .5f, Vector2.zero, new Vector2(380, 44));
        hudData.FindProperty("guardianStamina").objectReferenceValue =
            Label(hud.Find("Stamina"), "Stamina value", font, 18, Vector2.one * .5f, Vector2.zero, new Vector2(260, 36));
        var slots = hudData.FindProperty("slotIcons");
        slots.arraySize = 5;
        var skillBar = hud.Find("SkillBar");
        for (int i = 0; i < slots.arraySize; i++)
        {
            var slot = skillBar.Find("Slot" + i);
            slot.Find("Bg").GetComponent<Image>().color = Panel;
            var caption = slot.Find("Name").GetComponent<Text>();
            Place(caption.rectTransform, 25, 11, 113, 65);
            caption.fontSize = 21;
            caption.resizeTextForBestFit = true; caption.resizeTextMinSize = 16; caption.resizeTextMaxSize = 21;
            var icon = Portrait(slot, "Ability icon", -55, 10, 47);
            slots.GetArrayElementAtIndex(i).objectReferenceValue = icon;
        }
        hudData.ApplyModifiedPropertiesWithoutUndo();
    }

    static void BuildLoadout(GuardianFrontEnd front, Transform root, Font font, int order)
    {
        var shade = Stretch(root, "Skill loadouts", Vector2.zero);
        shade.SetSiblingIndex(order);
        var shadeImage = shade.gameObject.AddComponent<Image>();
        shadeImage.color = new Color(.02f, .04f, .07f, .85f);
        front.buildPanel = shade.gameObject;
        Slab(shade, "Loadout", 0, 0, 1400, 848, Panel);
        front.buildTitle = Copy(shade, font, "출전 스킬 구성", -158, 352, 968, 60, 42, Color.white);
        Copy(shade, font, "선택한 구성의 다섯 기술을 모두 최종 단계로 장착합니다.", -116, 295, 1044, 39, 25, Pale);
        front.closeBuild = NewButton(shade, font, "Close", "닫기", 543, 362, 204, 56, Card);
        front.routeNames = new Text[10];
        front.routeDetails = new Text[10];
        for (int side = 0; side < 2; side++)
        {
            float x = side == 0 ? -335 : 335;
            var heading = Copy(shade, font, "", x, 225, 606, 47, 33, side == 0 ? Teal : Gold);
            if (side == 0) front.buildAHeading = heading; else front.buildBHeading = heading;
            for (int i = 0; i < 5; i++)
            {
                int index = side * 5 + i;
                float y = 165 - i * 96;
                front.routeNames[index] = Copy(shade, font, "", x, y, 606, 32, 27, Color.white);
                var desc = Copy(shade, font, "", x, y - 34, 606, 53, 22, Pale);
                desc.resizeTextForBestFit = true; desc.resizeTextMinSize = 19; desc.resizeTextMaxSize = 22;
                front.routeDetails[index] = desc;
            }
            var button = NewButton(shade, font, side == 0 ? "Choose A" : "Choose B",
                side == 0 ? "구성 A 장착" : "구성 B 장착", x, -349, 608, 68, Card);
            if (side == 0) front.chooseA = button; else front.chooseB = button;
        }
        shade.gameObject.SetActive(false);
    }

    static void Backdrop(RectTransform parent, Texture2D art)
    {
        parent.anchorMin = Vector2.zero; parent.anchorMax = Vector2.one;
        parent.offsetMin = parent.offsetMax = Vector2.zero;
        var background = parent.Find("Bg").GetComponent<Image>();
        background.color = new Color(.08f, .15f, .20f);
        var plate = Stretch(parent, "Key art", Vector2.zero);
        plate.SetSiblingIndex(1);
        var image = plate.gameObject.AddComponent<RawImage>();
        image.texture = art;
        image.color = new Color(.72f, .76f, .84f);
        image.raycastTarget = false;
        var aspect = plate.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        aspect.aspectRatio = (float)art.width / art.height;
    }

    static void Slab(Transform parent, string name, float x, float y, float w, float h, Color tint)
    {
        var r = Rect(parent, name, Vector2.one * .5f, new Vector2(x, y), new Vector2(w, h));
        if (name != "Accent") r.SetSiblingIndex(2);
        var image = r.gameObject.AddComponent<Image>();
        image.color = tint; image.raycastTarget = false;
    }

    static Text Copy(Transform parent, Font font, string value, float x, float y, float w, float h, int size, Color tint)
    {
        var t = Label(parent, value.Length == 0 ? "Details" : value, font, size, Vector2.one * .5f, new Vector2(x, y), new Vector2(w, h));
        return Type(t, value, size, tint, TextAnchor.MiddleLeft);
    }

    static Image Portrait(Transform parent, string id, float x, float y, float size)
    {
        var r = Rect(parent, id, Vector2.one * .5f, new Vector2(x, y), Vector2.one * size);
        var image = r.gameObject.AddComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = false;
        return image;
    }

    static Text Type(Text t, string value, int size, Color tint, TextAnchor alignment)
    {
        var outline = t.GetComponent<Outline>();
        if (outline) Object.DestroyImmediate(outline);
        t.text = value; t.color = tint; t.fontSize = size; t.alignment = alignment;
        return t;
    }

    static void Place(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = Vector2.one * .5f;
        r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h);
    }

    static Button NewButton(Transform parent, Font font, string id, string value, float x, float y, float w, float h, Color tint)
    {
        var rt = Rect(parent, id, Vector2.one * .5f, Vector2.zero, Vector2.zero);
        var image = rt.gameObject.AddComponent<Image>();
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = image;
        Label(rt, "Text", font, 26, Vector2.one * .5f, Vector2.zero, Vector2.zero);
        StyleButton(b, value, x, y, w, h, tint);
        return b;
    }

    static void StyleButton(Button b, string value, float x, float y, float w, float h, Color tint, bool primary = false)
    {
        Place((RectTransform)b.transform, x, y, w, h);
        b.image.color = tint;
        var colors = b.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.18f, 1.22f, 1.25f);
        colors.selectedColor = Color.white; colors.pressedColor = new Color(.7f, .85f, .9f);
        colors.disabledColor = new Color(.64f, 1f, .89f, 1f);
        b.colors = colors;
        var t = b.GetComponentInChildren<Text>(true);
        Place(t.rectTransform, 0, 0, w - 10, h - 4);
        Type(t, value, primary ? 33 : 26, primary ? Panel : Color.white, TextAnchor.MiddleCenter);
    }
}
