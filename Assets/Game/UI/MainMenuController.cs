using System.Collections;
using NarutoGame.Audio;
using NarutoGame.Core;
using NarutoGame.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NarutoGame.UI
{
    /// <summary>
    /// Gate 6 Main Menu Controller (Build Scene 0):
    ///   - Continue (if save exists), New Game, Load Slot (1..3), Settings, Controls Guide, Quit
    ///   - Async Loading Screen with progress bar & Vietnamese shinobi tips into OpenWorld_Shinobi
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        public static MainMenuController Instance { get; private set; }

        Font _font;
        GameObject _mainPanel;
        GameObject _subPanel;
        RectTransform _subContent;
        GameObject _loadingPanel;
        Image _loadingBarFill;
        Text _loadingText;
        Button _continueBtn;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            GameSaveSystem.LoadOrCreateSettings();
            BuildMenuUI();
        }

        public void StartNewGame()
        {
            GameSaveSystem.PendingLoadSlotOnSceneStart = -1;
            GameAudioManager.Instance?.PlaySfx("ui_click");
            StartCoroutine(LoadOpenWorldAsync());
        }

        public void ContinueLatestGame()
        {
            int slot = GameSaveSystem.FindMostRecentSlot();
            if (slot < 0) { StartNewGame(); return; }
            LoadSlotAndPlay(slot);
        }

        public void LoadSlotAndPlay(int slot)
        {
            GameSaveSystem.PendingLoadSlotOnSceneStart = slot;
            GameAudioManager.Instance?.PlaySfx("ui_click");
            StartCoroutine(LoadOpenWorldAsync());
        }

        IEnumerator LoadOpenWorldAsync()
        {
            if (_mainPanel != null) _mainPanel.SetActive(false);
            if (_subPanel != null) _subPanel.SetActive(false);
            if (_loadingPanel != null) _loadingPanel.SetActive(true);

            var op = SceneManager.LoadSceneAsync("OpenWorld_Shinobi", LoadSceneMode.Single);
            while (op != null && !op.isDone)
            {
                float p = Mathf.Clamp01(op.progress / 0.9f);
                if (_loadingBarFill != null) _loadingBarFill.fillAmount = p;
                if (_loadingText != null) _loadingText.text = $"Đang tải Thế Giới Mở Nhẫn Giới (13 Làng • 4.000×4.000m)... {Mathf.RoundToInt(p * 100)}%";
                yield return null;
            }
        }

        void BuildMenuUI()
        {
            if (FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            var cgo = new GameObject("MainMenuCanvas");
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            cgo.AddComponent<GraphicRaycaster>();

            // Left translucent anime menu column so Naruto & Konoha street shine clearly on the right!
            _mainPanel = Panel(cgo.transform, "LeftMenuColumn", new Vector2(0, 0), new Vector2(0, 1), new Vector2(310, 0), new Vector2(620, 0), new Color(0.05f, 0.07f, 0.12f, 0.84f));

            var title = Label(_mainPanel.transform, "Title", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -135), new Vector2(540, 110), 42, TextAnchor.MiddleLeft, new Color(1f, 0.72f, 0.22f));
            title.text = "NARUTO\nNHẪN GIỚI MỞ";

            var sub = Label(_mainPanel.transform, "Sub", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -220), new Vector2(540, 42), 18, TextAnchor.MiddleLeft, new Color(0.86f, 0.92f, 0.98f));
            sub.text = "Thế Giới Mở Anime 13 Làng • Phiên bản 1.0 (Fan Game)";

            float y = 135f;
            int recent = GameSaveSystem.FindMostRecentSlot();
            _continueBtn = Btn(_mainPanel.transform, "BtnContinue", new Vector2(0.5f, 0.5f), new Vector2(460, 56), recent >= 0 ? $"Tiếp Tục (Ô {recent})" : "Tiếp Tục (Chưa có Save)", recent >= 0 ? new Color(0.86f, 0.48f, 0.12f) : new Color(0.28f, 0.30f, 0.36f));
            _continueBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-20, y);
            _continueBtn.interactable = recent >= 0;
            _continueBtn.onClick.AddListener(ContinueLatestGame);
            y -= 74f;

            var newBtn = Btn(_mainPanel.transform, "BtnNew", new Vector2(0.5f, 0.5f), new Vector2(460, 56), "Chơi Mới (New Game)", new Color(0.20f, 0.56f, 0.34f));
            newBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-20, y);
            newBtn.onClick.AddListener(StartNewGame);
            y -= 74f;

            var loadBtn = Btn(_mainPanel.transform, "BtnLoad", new Vector2(0.5f, 0.5f), new Vector2(460, 56), "Tải Game (3 Ô Lưu)", new Color(0.22f, 0.42f, 0.68f));
            loadBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-20, y);
            loadBtn.onClick.AddListener(ShowLoadSlotsPanel);
            y -= 74f;

            var setBtn = Btn(_mainPanel.transform, "BtnSettings", new Vector2(0.5f, 0.5f), new Vector2(460, 56), "Cài Đặt (Đồ Họa / Âm Thanh / Độ Khó)", new Color(0.24f, 0.34f, 0.52f));
            setBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-20, y);
            setBtn.onClick.AddListener(ShowSettingsPanel);
            y -= 74f;

            var ctrlBtn = Btn(_mainPanel.transform, "BtnControls", new Vector2(0.5f, 0.5f), new Vector2(460, 56), "Hướng Dẫn Điều Khiển", new Color(0.24f, 0.34f, 0.52f));
            ctrlBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-20, y);
            ctrlBtn.onClick.AddListener(ShowControlsPanel);
            y -= 74f;

            var quitBtn = Btn(_mainPanel.transform, "BtnQuit", new Vector2(0.5f, 0.5f), new Vector2(460, 56), "Thoát Game", new Color(0.66f, 0.20f, 0.20f));
            quitBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-20, y);
            quitBtn.onClick.AddListener(() => Application.Quit());

            var foot = Label(_mainPanel.transform, "Foot", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 36), new Vector2(540, 44), 14, TextAnchor.MiddleLeft, new Color(0.70f, 0.76f, 0.84f));
            foot.text = "Phiên bản 1.0.0 • Unity URP • Không dùng tài sản thương mại sao chép • Phụ đề hội thoại chờ giai đoạn sau (TODO_SUBTITLE)";

            // Right Sub-Panel (Load / Settings / Controls)
            _subPanel = Panel(cgo.transform, "RightSubPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(310, 0), new Vector2(920, 740), new Color(0.06f, 0.08f, 0.14f, 0.94f));
            _subContent = _subPanel.GetComponent<RectTransform>();
            _subPanel.SetActive(false);

            // Loading Screen Panel
            _loadingPanel = Panel(cgo.transform, "LoadingOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.10f, 1f));
            _loadingText = Label(_loadingPanel.transform, "LoadTxt", new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(1100, 48), 26, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.36f));
            _loadingText.text = "Đang khởi tạo Nhẫn Giới...";
            var tip = Label(_loadingPanel.transform, "LoadTip", new Vector2(0.5f, 0.36f), new Vector2(0.5f, 0.36f), Vector2.zero, new Vector2(1100, 48), 18, TextAnchor.MiddleCenter, new Color(0.84f, 0.90f, 0.98f));
            tip.text = "Mẹo Nhẫn Giả: Giữ [Shift] khi chạy vào tường để leo vách bằng Chakra • Nhấn [M] xem Bản đồ Fog of War & Dịch Chuyển Nhanh!";
            var barBg = Panel(_loadingPanel.transform, "BarBg", new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.44f), Vector2.zero, new Vector2(820, 22), new Color(0.14f, 0.18f, 0.26f, 1f));
            var barFill = Panel(barBg.transform, "BarFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.96f, 0.62f, 0.14f, 1f));
            _loadingBarFill = barFill.GetComponent<Image>(); _loadingBarFill.type = Image.Type.Filled; _loadingBarFill.fillMethod = Image.FillMethod.Horizontal; _loadingBarFill.fillAmount = 0.05f;
            _loadingPanel.SetActive(false);
        }

        void ClearSubPanel(string header)
        {
            _subPanel.SetActive(true);
            for (int i = _subContent.childCount - 1; i >= 0; i--) Destroy(_subContent.GetChild(i).gameObject);
            var h = Label(_subContent, "Hdr", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -45), new Vector2(840, 44), 26, TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.36f));
            h.text = header;
            var cl = Btn(_subContent, "CloseSub", new Vector2(1f, 0f), new Vector2(140, 42), "Đóng", new Color(0.65f, 0.22f, 0.22f));
            cl.GetComponent<RectTransform>().anchoredPosition = new Vector2(-95, 42);
            cl.onClick.AddListener(() => _subPanel.SetActive(false));
        }

        void ShowLoadSlotsPanel()
        {
            ClearSubPanel("TẢI TIẾN TRÌNH ĐÃ LƯU");
            float y = 180f;
            for (int slot = 1; slot <= 3; slot++)
            {
                int s = slot;
                var lbl = Label(_subContent, $"SL_{s}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-100, y), new Vector2(620, 56), 18, TextAnchor.MiddleLeft, Color.white);
                lbl.text = GameSaveSystem.GetSlotSummaryVi(s);
                bool exists = GameSaveSystem.SlotExists(s);
                var b = Btn(_subContent, $"Ld_{s}", new Vector2(0.5f, 0.5f), new Vector2(150, 44), exists ? "Tải Ô Này" : "Trống", exists ? new Color(0.22f, 0.58f, 0.36f) : Color.gray);
                b.GetComponent<RectTransform>().anchoredPosition = new Vector2(340, y);
                b.interactable = exists;
                b.onClick.AddListener(() => LoadSlotAndPlay(s));
                y -= 100f;
            }
        }

        void ShowSettingsPanel()
        {
            ClearSubPanel("CÀI ĐẶT HỆ THỐNG");
            var s = GameSaveSystem.LoadOrCreateSettings();
            string[] tiers = { "Thấp (Intel UHD)", "Trung bình (MSAA 2x)", "Cao (MSAA 4x)" };
            string[] diffs = { "Dễ (0.75x)", "Thường (1.0x)", "Khó (1.45x)" };

            var gB = Btn(_subContent, "Gfx", new Vector2(0.5f, 0.5f), new Vector2(640, 50), $"Đồ Họa: {tiers[Mathf.Clamp(s.graphicsTier, 0, 2)]}", new Color(0.22f, 0.44f, 0.72f));
            gB.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 170);
            gB.onClick.AddListener(() => { s.graphicsTier = (s.graphicsTier + 1) % 3; GameSaveSystem.ApplySettings(s); ShowSettingsPanel(); });

            var dB = Btn(_subContent, "Dif", new Vector2(0.5f, 0.5f), new Vector2(640, 50), $"Độ Khó: {diffs[Mathf.Clamp(s.difficulty, 0, 2)]}", new Color(0.68f, 0.36f, 0.22f));
            dB.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 95);
            dB.onClick.AddListener(() => { s.difficulty = (s.difficulty + 1) % 3; GameSaveSystem.ApplySettings(s); ShowSettingsPanel(); });

            var mB = Btn(_subContent, "Mus", new Vector2(0.5f, 0.5f), new Vector2(640, 50), $"Âm lượng Nhạc: {Mathf.RoundToInt(s.musicVolume * 100)}%  |  SFX: {Mathf.RoundToInt(s.sfxVolume * 100)}%", new Color(0.24f, 0.48f, 0.54f));
            mB.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 20);
            mB.onClick.AddListener(() => { s.musicVolume = s.musicVolume >= 0.95f ? 0f : Mathf.Clamp01(s.musicVolume + 0.25f); s.sfxVolume = s.musicVolume; GameSaveSystem.ApplySettings(s); ShowSettingsPanel(); });

            var aB = Btn(_subContent, "Acc", new Vector2(0.5f, 0.5f), new Vector2(640, 50), $"Giảm rung/chớp cho người nhạy cảm: {(s.reduceShakeAndFlash ? "BẬT" : "TẮT")}", new Color(0.38f, 0.34f, 0.58f));
            aB.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -55);
            aB.onClick.AddListener(() => { s.reduceShakeAndFlash = !s.reduceShakeAndFlash; GameSaveSystem.ApplySettings(s); ShowSettingsPanel(); });
        }

        void ShowControlsPanel()
        {
            ClearSubPanel("HƯỚNG DẪN ĐIỀU KHIỂN");
            var txt = Label(_subContent, "CtrlTxt", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(820, 520), 18, TextAnchor.UpperLeft, Color.white);
            txt.text =
                "• [W A S D] / Cần trái tay cầm: Di chuyển\n" +
                "• [Shift]: Chạy nhanh Nhẫn giả & Leo vách đá / tường bằng Chakra\n" +
                "• [Space]: Nhảy / Nhảy kép • Chạy trên mặt nước khi đủ Chakra (hết Chakra tự bơi)\n" +
                "• [Chuột Trái / J]: Combo 3 đòn • [K]: Đòn nặng • [R]: Ném Kunai\n" +
                "• [E]: Kỹ năng đặc trưng (Rasengan / Chidori / Anh Hoa Xung Kích / Raikiri)\n" +
                "• [X / V]: Chiêu cuối • [F]: Đỡ/Parry • [C]: Né Dash • [Q]: Khóa mục tiêu\n" +
                "• [1 - 4 / Tab]: Đổi nhân vật trong Đội 7\n" +
                "• [M]: Bản đồ Thế Giới Fog of War & Dịch Chuyển Nhanh\n" +
                "• [G]: Tương tác NPC • [Esc / I / J / K / P / B]: Menu / Túi đồ / Kỹ năng / Cửa hàng";
        }

        GameObject Panel(Transform p, string n, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 sz, Color c)
        {
            var go = new GameObject(n); go.transform.SetParent(p, false);
            var rt = go.AddComponent<RectTransform>(); rt.anchorMin = amin; rt.anchorMax = amax; rt.anchoredPosition = pos; rt.sizeDelta = sz;
            go.AddComponent<Image>().color = c; return go;
        }
        Text Label(Transform p, string n, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 sz, int fz, TextAnchor al, Color c)
        {
            var go = new GameObject(n); go.transform.SetParent(p, false);
            var rt = go.AddComponent<RectTransform>(); rt.anchorMin = amin; rt.anchorMax = amax; rt.anchoredPosition = pos; rt.sizeDelta = sz;
            var t = go.AddComponent<Text>(); t.font = _font; t.fontSize = fz; t.alignment = al; t.color = c;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }
        Button Btn(Transform p, string n, Vector2 anc, Vector2 sz, string txt, Color c)
        {
            var go = Panel(p, n, anc, anc, Vector2.zero, sz, c);
            var b = go.AddComponent<Button>();
            Label(go.transform, "L", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 18, TextAnchor.MiddleCenter, Color.white).text = txt;
            return b;
        }
    }
}
