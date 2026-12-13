using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Modal "Hướng dẫn chơi" cho Jumper Jam.
/// - Tự dựng toàn bộ giao diện bằng code (không cần tạo prefab/panel thủ công).
/// - Có các tab: Điều khiển, Nhân vật, Vật phẩm, Kẻ thù, Bục nhảy; mỗi tab cuộn được.
/// - Mở bằng nút "Hướng dẫn" (kéo nút vào ô Open Button) hoặc gọi GuideModal.Open() từ code.
/// - Đóng bằng nút X, bấm ra ngoài khung, hoặc phím Esc / nút Back (Android).
/// </summary>
public class GuideModal : MonoBehaviour
{
    // ====================== Dữ liệu ======================
    [Serializable]
    public class GuideEntry
    {
        public string title;
        [TextArea(2, 6)] public string description;
        public Sprite icon;
        [Tooltip("Tên sprite dùng cho nút 'Tự động gắn hình' (vd: coin, heart, bird)")]
        public string spriteKey;
    }

    [Serializable]
    public class GuideTab
    {
        public string tabName;
        public List<GuideEntry> entries = new List<GuideEntry>();
    }

    // ====================== Cài đặt ======================
    [Header("Nút mở hướng dẫn (UI Button)")]
    [SerializeField] private Button openButton;

    [Header("Nội dung (có thể sửa trực tiếp trong Inspector)")]
    public List<GuideTab> tabs = new List<GuideTab>();

    [Header("Tùy chọn")]
    [Tooltip("Để trống = dùng font mặc định của Unity. Nếu chữ tiếng Việt bị lỗi ô vuông, kéo font hỗ trợ tiếng Việt vào đây.")]
    [SerializeField] private Font font;
    [SerializeField] private bool pauseGameWhileOpen = false;
    [SerializeField] private string openSfx = "pause";
    [SerializeField] private string closeSfx = "resume";
    [SerializeField] private string tabSfx = "click";

    [Header("Màu sắc")]
    [SerializeField] private Color overlayColor = new Color(0f, 0f, 0f, 0.65f);
    [SerializeField] private Color borderColor = new Color32(122, 76, 32, 255);
    [SerializeField] private Color panelColor = new Color32(255, 245, 218, 255);
    [SerializeField] private Color rowColor = new Color32(255, 252, 240, 255);
    [SerializeField] private Color titleColor = new Color32(122, 76, 32, 255);
    [SerializeField] private Color bodyColor = new Color32(84, 64, 44, 255);
    [SerializeField] private Color tabActive = new Color32(255, 172, 40, 255);
    [SerializeField] private Color tabInactive = new Color32(205, 170, 120, 255);
    [SerializeField] private Color closeColor = new Color32(236, 88, 88, 255);

    [Header("Cỡ chữ (canvas 1080x1920)")]
    [SerializeField] private int headerSize = 54;
    [SerializeField] private int entryTitleSize = 40;
    [SerializeField] private int entryBodySize = 32;

    // ====================== Nội bộ ======================
    private RectTransform root;
    private CanvasGroup group;
    private RectTransform panel;
    private Sprite roundSprite;
    private readonly List<GameObject> pages = new List<GameObject>();
    private readonly List<ScrollRect> scrolls = new List<ScrollRect>();
    private readonly List<Image> tabImages = new List<Image>();
    private bool isOpen;
    private float prevTimeScale = 1f;
    private Coroutine anim;

    // Cho biết hộp hướng dẫn đang mở hay không.
    public bool IsOpen => isOpen;

    // ====================== Vòng đời ======================
    private void Reset()
    {
        // Unity gọi Reset khi mới gắn component hoặc bấm Reset trong Inspector: nạp sẵn nội dung mặc định.
        LoadDefaultContent();
    }

    // Unity tự gọi 1 lần khi object được tạo: nạp nội dung mặc định nếu thiếu và gắn sự kiện cho nút mở (giao diện dựng muộn ở Open).
    private void Awake()
    {
        // Nếu chưa có tab nào thì nạp nội dung mặc định.
        if (tabs == null || tabs.Count == 0) LoadDefaultContent();

        // Nếu chưa kéo nút vào Inspector thì thử lấy Button trên chính object này.
        if (openButton == null) openButton = GetComponent<Button>();
        // Nếu có nút thì đăng ký Open chạy khi bấm (giao diện chỉ được dựng khi mở lần đầu).
        if (openButton != null) openButton.onClick.AddListener(Open);
    }

    // Unity tự gọi khi object bị hủy: dọn dẹp tài nguyên/sự kiện.
    private void OnDestroy()
    {
        // Hủy đăng ký sự kiện bấm của nút mở.
        if (openButton != null) openButton.onClick.RemoveListener(Open);
        // Nếu đang mở và đã tạm dừng game thì trả timeScale về giá trị cũ để game không bị đứng.
        if (isOpen && pauseGameWhileOpen) Time.timeScale = prevTimeScale;
    }

    // Unity gọi mỗi khung hình: kiểm tra phím/thao tác người dùng (ví dụ đóng hộp).
    private void Update()
    {
// Phím Esc (nút Back trên Android) đóng hộp khi đang mở; #if chỉ biên dịch khi dùng Input Manager cũ.
#if ENABLE_LEGACY_INPUT_MANAGER
        if (isOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
#endif
    }

    // ====================== Mở / đóng ======================
    public void Open()
    {
        if (isOpen) return;
        // Lần mở đầu tiên: dựng giao diện bằng code.
        if (root == null) BuildUI();
        if (root == null) return;   // không tìm thấy Canvas

        // Đánh dấu đang mở và phát âm thanh mở.
        isOpen = true;
        PlaySfx(openSfx);

        // Nếu cấu hình tạm dừng game: lưu timeScale hiện tại rồi đặt về 0 để dừng thời gian.
        if (pauseGameWhileOpen)
        {
            prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }

        // Hiện tab đầu tiên (không phát âm thanh) rồi chạy hiệu ứng mở.
        SelectTab(0, false);
        // Nếu đang có hiệu ứng khác chạy thì dừng để không chồng nhau.
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(Animate(true));
    }

    // Đóng hộp hướng dẫn (có hiệu ứng).
    public void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        PlaySfx(closeSfx);

        // Trả timeScale về giá trị cũ nếu lúc mở đã tạm dừng game.
        if (pauseGameWhileOpen) Time.timeScale = prevTimeScale;

        // Dừng hiệu ứng đang chạy (nếu có) rồi chạy hiệu ứng đóng.
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(Animate(false));
    }

    // Coroutine chạy hiệu ứng mở/đóng hộp theo thời gian.
    private IEnumerator Animate(bool opening)
    {
        // Khi mở: bật root và đưa lên trên cùng các UI khác.
        if (opening)
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
        }
        // Khi mở thì cho phép bấm; khi đóng thì chặn bấm trong lúc mờ dần.
        group.blocksRaycasts = opening;
        group.interactable = opening;

        // Chuẩn bị hiệu ứng: dur = thời lượng, t = thời gian đã trôi; a0->a1 là độ mờ, s0->s1 là tỉ lệ phóng.
        float dur = 0.18f, t = 0f;
        float a0 = opening ? 0f : group.alpha;
        float a1 = opening ? 1f : 0f;
        float s0 = opening ? 0.88f : panel.localScale.x;
        float s1 = opening ? 1f : 0.9f;

        // Lặp mỗi khung hình cho đến khi hết thời lượng.
        while (t < dur)
        {
            // Tăng t theo thời gian thực (unscaled) để hiệu ứng vẫn chạy khi game tạm dừng.
            t += Time.unscaledDeltaTime;
            // k = tiến độ hiệu ứng từ 0 đến 1.
            float k = Mathf.Clamp01(t / dur);
            k = 1f - (1f - k) * (1f - k);   // ease-out
            // Nội suy (Lerp) độ mờ và kích thước từ giá trị đầu đến giá trị cuối theo k.
            group.alpha = Mathf.Lerp(a0, a1, k);
            panel.localScale = Vector3.one * Mathf.Lerp(s0, s1, k);
            // yield return null: chờ sang khung hình kế tiếp rồi chạy tiếp vòng lặp.
            yield return null;
        }

        // Hết hiệu ứng: đặt chính xác giá trị cuối.
        group.alpha = a1;
        panel.localScale = Vector3.one * s1;
        // Nếu vừa đóng xong thì ẩn root.
        if (!opening) root.gameObject.SetActive(false);
        anim = null;
    }

    // Chuyển sang tab số index; sound=true thì phát âm thanh bấm.
    private void SelectTab(int index, bool sound)
    {
        if (sound) PlaySfx(tabSfx);

        // Bật trang được chọn, tắt các trang còn lại; tab được chọn đổi sang màu nổi bật.
        for (int i = 0; i < pages.Count; i++)
        {
            pages[i].SetActive(i == index);
            tabImages[i].color = (i == index) ? tabActive : tabInactive;
        }

        // Cập nhật layout rồi cuộn trang về đầu (1 = trên cùng) nếu index hợp lệ.
        Canvas.ForceUpdateCanvases();
        if (index >= 0 && index < scrolls.Count) scrolls[index].verticalNormalizedPosition = 1f;
    }

    // Phát âm thanh hiệu ứng theo tên nếu có AudioManager.
    private void PlaySfx(string sfxName)
    {
        if (string.IsNullOrEmpty(sfxName) || AudioManager.Instance == null) return;
        AudioManager.Play(sfxName);
    }

    // ====================== Dựng giao diện ======================
    private void BuildUI()
    {
        // Bước 1: tìm Canvas - ưu tiên Canvas cha, nếu không có thì tìm Canvas gốc cùng scene.
        Canvas canvas = GetComponentInParent<Canvas>();
        // if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            var scene = gameObject.scene;
            foreach (var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (cv.gameObject.scene == scene && cv.isRootCanvas) { canvas = cv; break; }
            }
        }
        // Không có Canvas thì báo lỗi và dừng dựng giao diện.
        if (canvas == null)
        {
            Debug.LogError("[GuideModal] Khong tim thay Canvas trong scene! (Hierarchy > chuot phai > UI > Canvas)");
            return;
        }
        // Dùng Canvas gốc để khung phủ toàn màn hình.
        canvas = canvas.rootCanvas;

        // Tạo sprite bo góc bằng code để dùng cho các khung.
        roundSprite = MakeRoundedSprite(64, 22);

        // Root (chứa overlay + khung), luôn nằm trên cùng
        root = NewRT("GuideModal_Root", canvas.transform);
        Stretch(root, Vector2.zero, Vector2.zero);
        group = root.gameObject.AddComponent<CanvasGroup>();

        // Lớp nền tối: bấm ra ngoài để đóng
        var overlay = NewRT("Overlay", root);
        Stretch(overlay, Vector2.zero, Vector2.zero);
        var overlayImg = overlay.gameObject.AddComponent<Image>();
        overlayImg.color = overlayColor;
        var overlayBtn = overlay.gameObject.AddComponent<Button>();
        overlayBtn.transition = Selectable.Transition.None;
        overlayBtn.targetGraphic = overlayImg;
        // Bấm vào lớp nền sẽ gọi Close.
        overlayBtn.onClick.AddListener(Close);

        // Khung viền
        panel = NewRT("Panel", root);
        panel.anchorMin = new Vector2(0.04f, 0.07f);
        panel.anchorMax = new Vector2(0.96f, 0.93f);
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;
        var border = panel.gameObject.AddComponent<Image>();
        border.sprite = roundSprite;
        // Sliced (9-slice): giãn khung mà giữ nguyên góc bo tròn.
        border.type = Image.Type.Sliced;
        border.color = borderColor;

        // Khung bên trong
        var inner = NewRT("Inner", panel);
        Stretch(inner, new Vector2(10, 10), new Vector2(-10, -10));
        var innerImg = inner.gameObject.AddComponent<Image>();
        innerImg.sprite = roundSprite;
        innerImg.type = Image.Type.Sliced;
        innerImg.color = panelColor;

        // Tiêu đề
        var header = NewRT("Header", inner);
        TopStretch(header, 110f, -16f, 110f);
        var headerText = AddText(header, "HƯỚNG DẪN CHƠI", headerSize, FontStyle.Bold, titleColor);
        headerText.alignment = TextAnchor.MiddleCenter;
        headerText.rectTransform.anchorMin = Vector2.zero;
        headerText.rectTransform.anchorMax = Vector2.one;
        headerText.rectTransform.offsetMin = Vector2.zero;
        headerText.rectTransform.offsetMax = Vector2.zero;

        // Nút đóng (X)
        var closeRT = NewRT("CloseButton", inner);
        closeRT.anchorMin = closeRT.anchorMax = new Vector2(1, 1);
        closeRT.pivot = new Vector2(1, 1);
        closeRT.sizeDelta = new Vector2(88, 88);
        closeRT.anchoredPosition = new Vector2(-18, -18);
        var closeImg = closeRT.gameObject.AddComponent<Image>();
        closeImg.sprite = roundSprite;
        closeImg.type = Image.Type.Sliced;
        closeImg.color = closeColor;
        var closeBtn = closeRT.gameObject.AddComponent<Button>();
        closeBtn.targetGraphic = closeImg;
        closeBtn.transition = Selectable.Transition.None;
        closeBtn.onClick.AddListener(Close);
        var closeTxtRT = NewRT("X", closeRT);
        Stretch(closeTxtRT, Vector2.zero, Vector2.zero);
        var closeTxt = closeTxtRT.gameObject.AddComponent<Text>();
        closeTxt.font = GetFont();
        closeTxt.text = "X";
        closeTxt.fontSize = 48;
        closeTxt.fontStyle = FontStyle.Bold;
        closeTxt.alignment = TextAnchor.MiddleCenter;
        closeTxt.color = Color.white;
        closeTxt.raycastTarget = false;

        // Hàng tab
        var tabsRow = NewRT("Tabs", inner);
        TopStretch(tabsRow, 86f, -140f, 30f);
        var hlg = tabsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        // Vùng nội dung
        var content = NewRT("Content", inner);
        Stretch(content, new Vector2(30, 30), new Vector2(-30, -250));

        // Tạo nút tab và trang nội dung cho từng tab trong danh sách.
        pages.Clear(); scrolls.Clear(); tabImages.Clear();
        for (int i = 0; i < tabs.Count; i++)
        {
            tabImages.Add(BuildTabButton(tabsRow, tabs[i].tabName, i));
            pages.Add(BuildPage(content, tabs[i]));
        }

        // Ẩn root cho đến khi người dùng bấm mở.
        root.gameObject.SetActive(false);
    }

    // Tạo nút tab với nhãn cho tab số index; trả về Image nền của nút.
    private Image BuildTabButton(RectTransform parent, string label, int index)
    {
        var rt = NewRT("Tab_" + label, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = roundSprite;
        img.type = Image.Type.Sliced;
        img.color = tabInactive;

        // Biến ô thành nút; transition None vì màu do SelectTab điều khiển.
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;
        // Lưu index vào biến riêng để lambda bên dưới dùng đúng giá trị của tab này.
        int i = index;
        btn.onClick.AddListener(() => SelectTab(i, true));

        // Tạo chữ nhãn trong nút, tự co cỡ chữ cho vừa (best fit).
        var tRT = NewRT("Label", rt);
        Stretch(tRT, new Vector2(6, 4), new Vector2(-6, -4));
        var txt = tRT.gameObject.AddComponent<Text>();
        txt.font = GetFont();
        txt.text = label;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.fontStyle = FontStyle.Bold;
        txt.color = Color.white;
        txt.raycastTarget = false;
        txt.resizeTextForBestFit = true;
        txt.resizeTextMinSize = 14;
        txt.resizeTextMaxSize = 34;
        return img;
    }

    // Tạo trang nội dung cho một tab hướng dẫn; trả về GameObject của trang.
    private GameObject BuildPage(RectTransform parent, GuideTab tab)
    {
        var page = NewRT("Page_" + tab.tabName, parent);
        Stretch(page, Vector2.zero, Vector2.zero);
        // Tạo vùng cuộn cho trang.
        var scroll = page.gameObject.AddComponent<ScrollRect>();

        // Viewport trong suốt, RectMask2D cắt phần nội dung tràn ra ngoài.
        var viewport = NewRT("Viewport", page);
        Stretch(viewport, Vector2.zero, Vector2.zero);
        var vImg = viewport.gameObject.AddComponent<Image>();
        vImg.color = new Color(0, 0, 0, 0);     // trong suốt nhưng nhận chuột để kéo cuộn
        viewport.gameObject.AddComponent<RectMask2D>();

        // Content: chứa các hàng, neo cạnh trên và cao theo nội dung.
        var content = NewRT("Content", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
        content.anchoredPosition = Vector2.zero;

        // Xếp các hàng mục theo chiều dọc.
        var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(6, 6, 6, 24);
        vlg.spacing = 16;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // Tự co chiều cao Content theo nội dung để cuộn được.
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        // Nối ScrollRect với viewport và content; chỉ cuộn dọc, kiểu đàn hồi, có quán tính.
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 40f;
        scroll.inertia = true;

        // Tạo một hàng cho mỗi mục hướng dẫn trong tab.
        foreach (var e in tab.entries) BuildRow(content, e);

        // Lưu ScrollRect để SelectTab cuộn về đầu; ẩn trang cho đến khi được chọn.
        scrolls.Add(scroll);
        page.gameObject.SetActive(false);
        return page.gameObject;
    }

    // Tạo một hàng mục hướng dẫn (tiêu đề, mô tả, hình minh họa).
    private void BuildRow(RectTransform parent, GuideEntry e)
    {
        // Tạo nền hàng bo góc.
        var row = NewRT("Row_" + e.title, parent);
        var bg = row.gameObject.AddComponent<Image>();
        bg.sprite = roundSprite;
        bg.type = Image.Type.Sliced;
        bg.color = rowColor;

        // Xếp icon và chữ theo hàng ngang.
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(22, 22, 18, 18);
        h.spacing = 24;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;

        var rowLE = row.gameObject.AddComponent<LayoutElement>();
        rowLE.minHeight = 160;

        // Nếu mục có hình minh họa thì tạo ô icon bên trái.
        if (e.icon != null)
        {
            var iconRT = NewRT("Icon", row);
            var img = iconRT.gameObject.AddComponent<Image>();
            img.sprite = e.icon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var le = iconRT.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 170; le.preferredWidth = 170;
            le.minHeight = 130; le.preferredHeight = 130;
            le.flexibleWidth = 0;
        }

        // Cột chữ bên phải: tiêu đề và mô tả xếp dọc, chiếm phần chiều rộng còn lại.
        var col = NewRT("Text", row);
        var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 6;
        v.childAlignment = TextAnchor.MiddleLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var colLE = col.gameObject.AddComponent<LayoutElement>();
        colLE.flexibleWidth = 1;
        colLE.minWidth = 100;

        // Thêm chữ tiêu đề rồi chữ mô tả.
        AddText(col, e.title, entryTitleSize, FontStyle.Bold, titleColor);
        AddText(col, e.description, entryBodySize, FontStyle.Normal, bodyColor);
    }

    // ====================== Hàm hỗ trợ ======================
    private Font GetFont()
    {
        // Ưu tiên font được gán trong Inspector.
        if (font != null) return font;
        Font f = null;
        // Thử lấy font tích hợp của Unity; nếu lỗi (try/catch) thì bỏ qua.
        try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        // Vẫn chưa có font thì dùng font hệ thống Arial.
        if (f == null) f = Font.CreateDynamicFontFromOSFont("Arial", 16);
        return f;
    }

    // Tạo một đối tượng Text với nội dung, cỡ chữ, kiểu và màu cho trước; trả về Text.
    private Text AddText(RectTransform parent, string content, int size, FontStyle style, Color color)
    {
        // Tạo object chứa Text rồi cấu hình các thuộc tính.
        var rt = NewRT("Text", parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = GetFont();
        t.text = content;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAnchor.UpperLeft;
        // Wrap: tự xuống dòng khi hết chiều rộng; Overflow dọc: không cắt chữ.
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        // Không nhận raycast để không cản việc bấm/kéo cuộn.
        t.raycastTarget = false;
        return t;
    }

    // Tạo GameObject mới có RectTransform dưới parent; trả về RectTransform.
    private static RectTransform NewRT(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        // SetParent(parent, false): giữ tọa độ cục bộ, không giữ vị trí thế giới.
        rt.SetParent(parent, false);
        return rt;
    }

    // Kéo giãn RectTransform theo các lề offMin/offMax.
    private static void Stretch(RectTransform rt, Vector2 offMin, Vector2 offMax)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offMin;
        rt.offsetMax = offMax;
    }

    // Căn RectTransform bám cạnh trên với chiều cao, vị trí y và lề hai bên cho trước.
    private static void TopStretch(RectTransform rt, float height, float y, float sidePad)
    {
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(0.5f, 1);
        // Chiều rộng = -2 * lề: kéo giãn ngang rồi trừ lề hai bên.
        rt.sizeDelta = new Vector2(-2f * sidePad, height);
        rt.anchoredPosition = new Vector2(0, y);
    }

    /// <summary>Sinh sprite bo góc (9-slice) bằng code, không cần file ảnh.</summary>
    private static Sprite MakeRoundedSprite(int size, int radius)
    {
        // Tạo texture trống để vẽ từng pixel.
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        // Mảng pixel một chiều có size * size phần tử.
        var px = new Color32[size * size];
        // Duyệt từng pixel (x, y) của texture.
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // (cx, cy) là điểm gần nhất trong vùng lõi (đã trừ bán kính); pixel ở góc sẽ nằm xa điểm này.
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                // dist = khoảng cách từ pixel đến điểm lõi.
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                // Độ trong suốt: trong bán kính thì 1, ở viền mờ dần (khử răng cưa).
                float a = Mathf.Clamp01(radius - dist + 0.5f);
                // Ghi pixel trắng với alpha vừa tính; chỉ số y * size + x vì mảng là một chiều.
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        // Ghi mảng pixel lên texture rồi Apply để áp dụng.
        tex.SetPixels32(px);
        tex.Apply();
        // Tạo Sprite 9-slice: Vector4 là 4 lề viền bằng bán kính để góc không méo khi giãn.
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
    }

    // ====================== Nội dung mặc định ======================
    // (Công dụng bên dưới là mô tả gợi ý - bạn sửa trong Inspector cho khớp luật game thật.)
    [ContextMenu("Nạp lại nội dung mặc định")]
    private void LoadDefaultContent()
    {
        // Tạo danh sách tab mặc định; mỗi tab chứa các mục E(tiêu đề, mô tả, khóa sprite).
        tabs = new List<GuideTab>
        {
            new GuideTab { tabName = "Điều khiển", entries = new List<GuideEntry>
            {
                E("Di chuyển", "Nghiêng điện thoại hoặc chạm và giữ nửa trái / nửa phải màn hình để mèo đi sang hai bên (máy tính: phím ← → hoặc A / D).", ""),
                E("Tự động nhảy", "Mèo tự nảy lên mỗi khi rơi xuống và chạm bục. Hãy căn đúng chỗ để đáp xuống bục tiếp theo!", ""),
                E("Đi xuyên mép màn hình", "Đi ra mép trái sẽ xuất hiện ở mép phải (và ngược lại), giúp bạn với tới những bục ở xa.", ""),
                E("Mục tiêu", "Leo càng cao càng tốt. Độ cao và số xu nhặt được sẽ tính thành điểm. Rơi khỏi màn hình hoặc hết tim là thua.", ""),
            }},
            new GuideTab { tabName = "Nhân vật", entries = new List<GuideEntry>
            {
                E("Mèo Jumper", "Nhân vật chính của game. Chú mèo đeo ba lô vàng luôn sẵn sàng cho chuyến leo núi mây!", "idle"),
                E("Chạy", "Khi bạn nghiêng hoặc chạm sang trái / phải, mèo sẽ chạy theo hướng đó.", "run"),
                E("Nhảy", "Mèo bật lên khi chạm bục. Nhảy càng cao thì càng dễ tránh kẻ thù.", "jump"),
                E("Rơi", "Sau khi lên đến đỉnh nhảy, mèo rơi xuống. Đây là lúc bạn cần canh bục tiếp theo.", "fall"),
                E("Bị thương", "Chạm kẻ thù sẽ mất 1 tim. Hết 3 tim là Game Over.", "hurt_die"),
            }},
            new GuideTab { tabName = "Vật phẩm", entries = new List<GuideEntry>
            {
                E("Xu vàng", "Nhặt để cộng xu. Xu dùng để mở khóa nhân vật và vật phẩm.", "coin"),
                E("Ngôi sao", "Nhận điểm thưởng lớn. Hãy cố gắng nhặt khi có thể!", "star"),
                E("Trái tim", "Hồi 1 trái tim máu (tối đa 3 tim).", "heart"),
                E("Kim cương", "Vật phẩm hiếm, dùng để đổi những phần thưởng đặc biệt.", "diamond"),
                E("Nam châm", "Hút các đồng xu và kim cương xung quanh trong vài giây.", "magnet"),
                E("Thuốc hồi máu", "Hồi đầy toàn bộ tim máu của bạn.", "potion"),
            }},
            new GuideTab { tabName = "Kẻ thù", entries = new List<GuideEntry>
            {
                E("Chim", "Bay ngang qua màn hình. Chạm vào sẽ mất 1 tim, nhưng bạn có thể nhảy lên đầu để hạ nó.", "bird"),
                E("Quái gai", "Đứng yên trên bục. Đừng đáp xuống đầu nó, gai sẽ làm bạn mất 1 tim!", "spike"),
                E("Quái bóng", "Lơ lửng và trôi chậm. Chạm vào sẽ mất 1 tim, hãy đi vòng qua.", "ghost"),
                E("Robot", "Tuần tra qua lại trên bục. Nhảy lên đầu để hạ gục.", "robot"),
                E("Mây sấm", "Phóng sét theo chu kỳ. Nghe tiếng sấm cảnh báo là phải né ngay.", "storm_cloud"),
            }},
            new GuideTab { tabName = "Bục nhảy", entries = new List<GuideEntry>
            {
                E("Bục cỏ", "Bục thông thường, giúp mèo nảy lên với độ cao bình thường.", "grass_flower_1"),
                E("Bục lò xo", "Nảy rất cao, giúp bạn vượt xa nhiều bục cùng lúc.", "spring"),
                E("Bục gỗ", "Giòn và dễ vỡ, chỉ nảy được một lần rồi vỡ ngay.", "wood"),
                E("Bục băng", "Trơn trượt, mèo sẽ bị trượt thêm một đoạn khi tiếp đất.", "ice"),
                E("Bục di chuyển", "Trôi qua lại liên tục, hãy canh thời điểm để đáp xuống.", "moving"),
            }},
        };
    }

    // Hàm tắt tạo nhanh một GuideEntry từ tiêu đề, mô tả và khóa.
    private static GuideEntry E(string title, string desc, string key)
    {
        return new GuideEntry { title = title, description = desc, spriteKey = key };
    }

    // ====================== Chỉ trong Editor ======================
#if UNITY_EDITOR
    // Tự động gán sprite cho các mục hướng dẫn dựa trên khóa.
    [ContextMenu("Tự động gắn hình (theo spriteKey)")]
    private void AutoAssignSprites()
    {
        // Bước 1: quét mọi texture trong Assets, gom sprite vào từ điển theo tên.
        var map = new Dictionary<string, Sprite>();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            // Một file ảnh có thể chứa nhiều sprite nên duyệt tất cả asset con.
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                // Nếu asset là Sprite (pattern matching 'is Sprite sp').
                if (o is Sprite sp)
                {
                    string n = sp.name;
                    if (n.EndsWith("_0")) n = n.Substring(0, n.Length - 2);  // idle_0 -> idle
                    // Chỉ giữ sprite đầu tiên gặp cho mỗi tên.
                    if (!map.ContainsKey(n)) map[n] = sp;
                }
            }
        }

        // Bước 2: gán icon cho từng mục theo spriteKey; ok = số mục gán được, miss = số mục thiếu hình.
        int ok = 0, miss = 0;
        foreach (var tab in tabs)
        {
            foreach (var e in tab.entries)
            {
                // Bỏ qua mục không có khóa.
                if (string.IsNullOrEmpty(e.spriteKey)) continue;
                // TryGetValue: tìm khóa trong từ điển, out var s nhận kết quả.
                if (map.TryGetValue(e.spriteKey, out var s)) { e.icon = s; ok++; }
                else { miss++; Debug.LogWarning($"[GuideModal] Khong tim thay sprite '{e.spriteKey}'"); }
            }
        }
        // Đánh dấu object đã đổi để Unity lưu lại thay đổi.
        EditorUtility.SetDirty(this);
        Debug.Log($"[GuideModal] Da gan {ok} hinh, thieu {miss} hinh.");
    }
#endif
}
