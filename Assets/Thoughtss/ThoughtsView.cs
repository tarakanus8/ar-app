using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Thoughtss
{
    internal sealed class ThoughtsView
    {
        private static readonly Color Ink = new Color32(19, 17, 26, 255);
        private static readonly Color Surface = new Color32(37, 32, 50, 255);
        private static readonly Color White = new Color32(248, 243, 255, 255);
        private static readonly Color Muted = new Color32(199, 186, 218, 255);
        private static readonly Color Lilac = new Color32(208, 183, 255, 255);
        private static readonly Color Lime = new Color32(217, 252, 144, 255);

        private readonly Font font;
        private readonly RectTransform root;
        private readonly RectTransform safe;
        private readonly RectTransform menu;
        private readonly RectTransform cameraPage;
        private readonly RectTransform demoControls;
        private readonly RectTransform cameraBackground;
        private readonly RectTransform cameraStatus;
        private readonly RectTransform progressPage;
        private readonly RectTransform bubble;
        private readonly Text bubbleLabel;
        private readonly Text bubbleText;
        private readonly StickerMesh[] stickerGraphics;
        private StickerQuad projectedSticker;
        private readonly Text status;
        private readonly Text progressTitle;
        private readonly Text progressText;
        private readonly Button achievementsTab;
        private readonly Button questsTab;
        private readonly Button shutter;
        private readonly Button tiltButton;
        private readonly RectTransform tiltGuide;
        private readonly Texture2D bubbleTexture;
        private readonly Texture2D controlsTexture;
        private readonly Sprite controlsBackdrop;
        private readonly Texture2D shutterTexture;
        private readonly Sprite shutterSprite;
        private string achievements;
        private string quests;

        public ThoughtsView(Transform parent, Font font, Action live, Action demo,
            Action progress, Action back, Action takePhoto)
        {
            this.font = font != null && font.dynamic && font.HasCharacter('Я')
                ? font
                : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            root = Rect(parent, "Interface", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 1280);
            scaler.matchWidthOrHeight = 0f;
            root.gameObject.AddComponent<GraphicRaycaster>();

            var eventSystem = new GameObject("Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetParent(parent, false);

            safe = Rect(root, "Safe area", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            ApplySafeArea();

            menu = FullPage("Menu");
            var menuArt = Panel(menu, "Cover", new Vector2(0, 0.35f), new Vector2(1, 0.93f),
                new Vector2(30, 0), new Vector2(-30, 0), Surface);
            var badge = Panel(menuArt, "67", new Vector2(0.58f, 0.53f), new Vector2(0.93f, 0.91f),
                Vector2.zero, Vector2.zero, Lime);
            badge.localRotation = Quaternion.Euler(0, 0, 8);
            Title(badge, "67", 104, Ink, TextAnchor.MiddleCenter);
            Copy(menuArt, "THOUGHTSS", 68, White, new Vector2(0.07f, 0.26f),
                new Vector2(0.95f, 0.49f), TextAnchor.MiddleLeft, true);
            Copy(menuArt, "Улыбнись в камеру — поймай мем.", 30, Muted,
                new Vector2(0.07f, 0.07f), new Vector2(0.93f, 0.24f), TextAnchor.MiddleLeft);
            MakeButton(menu, "Открыть камеру", 0.285f, live, Lime);
            MakeButton(menu, "Демо без камеры", 0.18f, demo, Lilac);
            MakeButton(menu, "Задания и достижения", 0.075f, progress, Surface);

            Copy(menu, "THOUGHTSS    /    " + Application.version, 21, Muted,
                new Vector2(.04f, .01f), new Vector2(.96f, .065f), TextAnchor.MiddleCenter);
            cameraBackground = Panel(root, "Camera background", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, Ink);
            cameraBackground.SetAsFirstSibling();
            var previewRect = Rect(cameraBackground, "Camera preview", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero);
            Preview = previewRect.gameObject.AddComponent<CameraPreview>();
            Preview.raycastTarget = false;
            Preview.color = Color.clear;
            cameraPage = Rect(safe, "Camera", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            controlsTexture = CreateControlsTexture();
            controlsBackdrop = Sprite.Create(controlsTexture, new Rect(0, 0, 48, 48),
                new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(23, 23, 23, 23));
            var heading = Rect(cameraPage, "Camera header", new Vector2(0, 1), Vector2.one,
                new Vector2(26, -76), new Vector2(-26, -14));
            var backButton = MakeButton(heading, "‹ Назад", 0, 0, .28f, 1, back, Surface, 24);
            StyleCameraControl(backButton.image);
            tiltButton = MakeButton(heading, "Наклоны", .69f, 0, 1, 1,
                () => SetTiltEnabled(!TiltEnabled), Surface, 24);
            StyleCameraControl(tiltButton.image);
            tiltGuide = Panel(cameraPage, "Tilt guide", new Vector2(.04f, 0), new Vector2(.96f, 0),
                new Vector2(0, 188), new Vector2(0, 332), Ink);
            StyleCameraControl(tiltGuide.GetComponent<Image>());
            GuideRow(.65f, "Наклон головы", "Влево", "Вправо", Lime, true);
            GuideRow(.35f, "Рот закрыт", "Грусть", "Злость", White, false);
            GuideRow(.05f, "Рот открыт", "Испуг", "Отвращение", White, false);
            cameraStatus = Panel(cameraPage, "Status", new Vector2(.06f, 0), new Vector2(.94f, 0),
                new Vector2(0, 14), new Vector2(0, 68), Surface);
            StyleCameraControl(cameraStatus.GetComponent<Image>());
            status = Copy(cameraStatus, "", 24, White, new Vector2(.04f, 0), new Vector2(.96f, 1),
                TextAnchor.MiddleCenter);

            var shutterArea = Rect(cameraPage, "Shutter area", new Vector2(.5f, 0),
                new Vector2(.5f, 0), new Vector2(-46, 78), new Vector2(46, 170));
            shutter = MakeButton(shutterArea, "Снимок", 0, 0, 1, 1, takePhoto, White);
            shutter.interactable = false;
            shutter.GetComponentInChildren<Text>().enabled = false;
            shutterTexture = CreateShutterTexture();
            shutterSprite = Sprite.Create(shutterTexture, new Rect(0, 0, 96, 96), new Vector2(.5f, .5f));
            shutter.image.sprite = shutterSprite;
            shutter.image.color = White;

            demoControls = Rect(cameraPage, "Demo controls", new Vector2(0, .12f), new Vector2(1, .31f),
                new Vector2(24, 0), new Vector2(-24, 0));
            var choices = (Reaction[])Enum.GetValues(typeof(Reaction));
            for (int i = 0; i < choices.Length; i++)
            {
                Reaction reaction = choices[i];
                float column = i % 4;
                float row = i < 4 ? .53f : 0f;
                MakeButton(demoControls, MemePhrases.Label(reaction), column * .25f, row,
                    column * .25f + .234f, row + .46f, () => DemoReaction?.Invoke(reaction), Surface, 21);
            }

            bubble = Rect(cameraPage, "AR phrase", new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                Vector2.zero, Vector2.zero);
            bubble.pivot = new Vector2(.5f, 0f);
            bubble.sizeDelta = new Vector2(ThoughtBubble.Width, ThoughtBubble.Height);
            bubbleTexture = ThoughtBubble.CreateTexture(Lilac);
            var bubbleBackground = bubble.gameObject.AddComponent<RawImage>();
            bubbleBackground.texture = bubbleTexture;
            bubbleBackground.raycastTarget = false;
            bubbleLabel = Copy(bubble, "", 18, new Color32(81, 52, 110, 255), new Vector2(.12f, .72f),
                new Vector2(.88f, .88f), TextAnchor.MiddleCenter, true);
            bubbleText = Copy(bubble, "", 31, Ink, new Vector2(.112f, .25f),
                new Vector2(.888f, .70f), TextAnchor.MiddleCenter, true);
            stickerGraphics = new[]
            {
                bubble.gameObject.AddComponent<StickerMesh>(),
                bubbleLabel.gameObject.AddComponent<StickerMesh>(),
                bubbleText.gameObject.AddComponent<StickerMesh>()
            };

            progressPage = FullPage("Progress");
            MakeButton(progressPage, "‹ Назад", 0.04f, .89f, .30f, .96f, back, Surface, 25);
            progressTitle = Copy(progressPage, "Твой прогресс", 55, White,
                new Vector2(.06f, .71f), new Vector2(.94f, .87f), TextAnchor.MiddleLeft, true);
            achievementsTab = MakeButton(progressPage, "Достижения", .06f, .62f, .49f, .70f,
                () => SelectProgress(false), Lime);
            questsTab = MakeButton(progressPage, "Сегодня", .51f, .62f, .94f, .70f,
                () => SelectProgress(true), Surface);
            var progressCard = Panel(progressPage, "Progress card", new Vector2(.06f, .18f), new Vector2(.94f, .59f),
                Vector2.zero, Vector2.zero, Surface);
            progressText = Copy(progressCard, "", 33, White, new Vector2(.07f, .06f),
                new Vector2(.93f, .94f), TextAnchor.MiddleLeft);
        }

        public CameraPreview Preview { get; }
        public bool TiltEnabled { get; private set; }

        private void GuideRow(float y, string state, string left, string right, Color color, bool bold)
        {
            Copy(tiltGuide, state, 23, color, new Vector2(.045f, y), new Vector2(.39f, y + .3f),
                TextAnchor.MiddleLeft, bold);
            Copy(tiltGuide, left, 23, color, new Vector2(.4f, y), new Vector2(.62f, y + .3f),
                TextAnchor.MiddleCenter, bold);
            Copy(tiltGuide, right, 23, color, new Vector2(.63f, y), new Vector2(.98f, y + .3f),
                TextAnchor.MiddleCenter, bold);
        }

        private void SetTiltEnabled(bool enabled)
        {
            TiltEnabled = enabled;
            tiltGuide.gameObject.SetActive(enabled);
            tiltButton.image.color = enabled ? Lime : (Color)new Color32(19, 17, 26, 190);
            tiltButton.GetComponentInChildren<Text>(true).color = enabled ? Ink : White;
        }

        public float TiltSlope(StickerQuad viewport)
        {
            var local = Preview.ProjectToPreview(viewport);
            float width = local.BottomRight.x - local.BottomLeft.x;
            return width > 1f ? (local.BottomLeft.y - local.BottomRight.y) / width : 0f;
        }

        public event Action<Reaction> DemoReaction;

        public void ShowMenu() => SelectPage(menu);

        public void ShowCamera(bool demo)
        {
            SelectPage(cameraPage, liveCamera: !demo);
            bubble.SetParent(demo ? cameraPage : Preview.rectTransform, false);
            bubble.anchoredPosition = Vector2.zero;
            bubble.sizeDelta = new Vector2(ThoughtBubble.Width, ThoughtBubble.Height);
            foreach (var graphic in stickerGraphics)
                graphic.ClearProjection();
            demoControls.gameObject.SetActive(demo);
            tiltButton.gameObject.SetActive(!demo);
            SetTiltEnabled(false);
            shutter.gameObject.SetActive(!demo && Application.platform == RuntimePlatform.Android);
            SetShutterReady(false);
            HidePhrase();
            SetStatus(demo ? "Демо · выбери выражение" : "Подключаем камеру…");
        }

        public void ShowProgress(string achievements, string quests)
        {
            SelectPage(progressPage);
            this.achievements = achievements;
            this.quests = quests;
            SelectProgress(false);
        }

        public void SetShutterReady(bool ready)
        {
            if (shutter.interactable != ready)
                shutter.interactable = ready;
        }

        public (string label, string phrase, float[] corners) GetPhotoSticker() =>
            bubble.gameObject.activeInHierarchy
                ? (bubbleLabel.text, bubbleText.text, Preview.PhotoCorners(projectedSticker))
                : ("", "", Array.Empty<float>());

        public void Release()
        {
            UnityEngine.Object.Destroy(bubbleTexture);
            UnityEngine.Object.Destroy(controlsBackdrop);
            UnityEngine.Object.Destroy(controlsTexture);
            UnityEngine.Object.Destroy(shutterSprite);
            UnityEngine.Object.Destroy(shutterTexture);
        }

        public void SetStatus(string text)
        {
            if (status.text == text)
                return;
            status.text = text;
            cameraStatus.gameObject.SetActive(text.Length > 0);
        }

        public void SetPhrase(string label, string phrase)
        {
            bubbleLabel.text = label;
            bubbleText.text = phrase;
        }

        public void PlaceFaceSticker(StickerQuad quad)
        {
            projectedSticker = Preview.ProjectToPreview(quad);
            foreach (var graphic in stickerGraphics)
                graphic.SetProjection(bubble, Preview.rectTransform, projectedSticker);
            bubble.gameObject.SetActive(true);
        }

        public void PlacePhrase(Vector2 viewport)
        {
            var screenPoint = new Vector2(viewport.x * Screen.width, viewport.y * Screen.height);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safe, screenPoint, null, out var point);

            Rect area = safe.rect;
            float halfWidth = Mathf.Min(bubble.sizeDelta.x, area.width - 32) / 2f;
            if (halfWidth <= 0 || area.height < 270)
                return;

            bubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, halfWidth * 2);
            float x = Mathf.Clamp(point.x, area.xMin + halfWidth + 16, area.xMax - halfWidth - 16);
            float y = Mathf.Clamp(point.y, area.yMin + 112, area.yMax - bubble.sizeDelta.y - 108);
            bubble.localPosition = new Vector3(x, y, 0);
            bubble.gameObject.SetActive(true);
        }

        public void HidePhrase() => bubble.gameObject.SetActive(false);

        private void SelectProgress(bool daily)
        {
            progressTitle.text = daily ? "Сегодня" : "Твой прогресс";
            progressText.text = daily ? quests : achievements;
            achievementsTab.image.color = daily ? Surface : Lime;
            questsTab.image.color = daily ? Lime : Surface;
            achievementsTab.GetComponentInChildren<Text>().color = daily ? White : Ink;
            questsTab.GetComponentInChildren<Text>().color = daily ? Ink : White;
        }

        private void SelectPage(RectTransform page, bool liveCamera = false)
        {
            ApplySafeArea();
            cameraBackground.gameObject.SetActive(liveCamera);
            menu.gameObject.SetActive(page == menu);
            cameraPage.gameObject.SetActive(page == cameraPage);
            progressPage.gameObject.SetActive(page == progressPage);
        }

        private void ApplySafeArea()
        {
            var area = Screen.safeArea;
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        }

        private RectTransform FullPage(string name) =>
            Panel(safe, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Ink);

        private Button MakeButton(RectTransform parent, string title, float y, Action action, Color color) =>
            MakeButton(parent, title, .044f, y, .956f, y + .087f, action, color);

        private Button MakeButton(RectTransform parent, string title, float x, float y, float right,
            float top, Action action, Color color, int size = 30)
        {
            var rect = Panel(parent, title, new Vector2(x, y), new Vector2(right, top),
                Vector2.zero, Vector2.zero, color);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(.93f, .93f, .93f);
            colors.pressedColor = new Color(.8f, .8f, .8f);
            button.colors = colors;
            button.targetGraphic = image;
            button.onClick.AddListener(() => action());
            var label = Title(rect, title, size, color.Equals(Surface) ? White : Ink, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            return button;
        }

        private Text Title(RectTransform parent, string content, int size, Color color, TextAnchor align) =>
            Copy(parent, content, size, color, Vector2.zero, Vector2.one, align);

        private Text Copy(RectTransform parent, string content, int size, Color color, Vector2 lower,
            Vector2 upper, TextAnchor align, bool bold = false)
        {
            var rect = Rect(parent, "Text", lower, upper, Vector2.zero, Vector2.zero);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.color = color;
            text.alignment = align;
            text.resizeTextForBestFit = font != null && font.dynamic;
            text.resizeTextMinSize = Mathf.Min(size, 17);
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            return text;
        }

        private void StyleCameraControl(Image image)
        {
            image.sprite = controlsBackdrop;
            image.type = Image.Type.Sliced;
            image.color = new Color32(19, 17, 26, 190);
        }

        private static Texture2D CreateControlsTexture()
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(23.5f, 23.5f));
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(23.5f - distance));
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D CreateShutterTexture()
        {
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(47.5f, 47.5f));
                    float inner = Mathf.Clamp01(34.5f - distance);
                    float ring = Mathf.Clamp01(46f - distance) * Mathf.Clamp01(distance - 40f);
                    float white = Mathf.Max(inner, ring);
                    float backing = .68f * Mathf.Clamp01(47.5f - distance);
                    float alpha = white + backing * (1f - white);
                    float shade = alpha > 0 ? white / alpha : 0;
                    pixels[y * size + x] = new Color(shade, shade, shade, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static RectTransform Panel(RectTransform parent, string name, Vector2 lower,
            Vector2 upper, Vector2 insetLower, Vector2 insetUpper, Color color)
        {
            var rect = Rect(parent, name, lower, upper, insetLower, insetUpper);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 lower,
            Vector2 upper, Vector2 insetLower, Vector2 insetUpper)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = lower;
            rect.anchorMax = upper;
            rect.offsetMin = insetLower;
            rect.offsetMax = insetUpper;
            return rect;
        }
    }
}
