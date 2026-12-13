using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Nút "Thoát game".
/// - Gắn vào nút Thoát (UI Button) hoặc kéo nút vào ô Quit Button.
/// - Bật "Require Confirm" để hiện hộp thoại xác nhận "Bạn có chắc muốn thoát?" (tự dựng bằng code).
/// - Trong Unity Editor sẽ dừng chế độ Play (vì Application.Quit() không có tác dụng trong Editor).
/// </summary>
public class QuitGameButton : MonoBehaviour, IPointerClickHandler
{
    [Header("Nút thoát (UI Button)")]
    [SerializeField] private Button quitButton;

    [Header("Xác nhận trước khi thoát")]
    [SerializeField] private bool requireConfirm = true;
    [SerializeField] private string confirmTitle = "Thoát game?";
    [SerializeField] private string confirmMessage = "Bạn có chắc muốn thoát Jumper Jam không?";
    [SerializeField] private string yesLabel = "Thoát";
    [SerializeField] private string noLabel = "Ở lại";

    [Header("Tùy chọn")]
    [Tooltip("Để trống = font mặc định. Nếu chữ tiếng Việt bị ô vuông, kéo font hỗ trợ tiếng Việt vào đây.")]
    [SerializeField] private Font font;
    [SerializeField] private string clickSfx = "click";

    [Header("Màu")]
    [SerializeField] private Color overlayColor = new Color(0f, 0f, 0f, 0.65f);
    [SerializeField] private Color borderColor = new Color32(122, 76, 32, 255);
    [SerializeField] private Color panelColor = new Color32(255, 245, 218, 255);
    [SerializeField] private Color titleColor = new Color32(122, 76, 32, 255);
    [SerializeField] private Color bodyColor = new Color32(84, 64, 44, 255);
    [SerializeField] private Color yesColor = new Color32(236, 88, 88, 255);
    [SerializeField] private Color noColor = new Color32(104, 186, 76, 255);

    private RectTransform root;
    private CanvasGroup group;
    private RectTransform panel;
    private Sprite roundSprite;
    private Coroutine anim;
    private bool isOpen;

    // Unity tự gọi 1 lần khi object được tạo: gắn sự kiện cho nút thoát.
    private void Awake()
    {
        // Nếu chưa kéo nút vào Inspector thì thử lấy Button trên chính object này.
        if (quitButton == null) quitButton = GetComponent<Button>();
        // Nếu có nút thì đăng ký OnQuitPressed chạy khi bấm.
        if (quitButton != null) quitButton.onClick.AddListener(OnQuitPressed);
    }

    // Unity tự gọi khi object bị hủy: gỡ các sự kiện đã đăng ký.
    private void OnDestroy()
    {
        if (quitButton != null) quitButton.onClick.RemoveListener(OnQuitPressed);
    }

    // Unity gọi mỗi khung hình: xử lý phím (ví dụ Back/Esc) để hỏi hoặc đóng xác nhận.
    private void Update()
    {
// Phím Esc (nút Back) đóng hộp xác nhận khi đang mở; #if chỉ biên dịch khi dùng Input Manager cũ.
#if ENABLE_LEGACY_INPUT_MANAGER
        if (isOpen && Input.GetKeyDown(KeyCode.Escape)) HideConfirm();
#endif
    }

    // ====================== Nhấn nút Thoát ======================
    /// <summary>Gọi hàm này từ Button.onClick nếu bạn không dùng ô Quit Button.</summary>
    public void OnQuitPressed()
    {
        // Phát âm thanh bấm.
        PlaySfx();
        // Cần xác nhận thì hiện hộp thoại, ngược lại thoát ngay.
        if (requireConfirm) ShowConfirm();
        else QuitNow();
    }

    /// <summary>Thoát ngay, không hỏi.</summary>
    public void QuitNow()
    {
        PlayerPrefs.Save();   // lưu cài đặt (âm lượng, bật/tắt nhạc...) trước khi thoát

// Biên dịch có điều kiện theo nền tảng: Editor thì dừng Play; WebGL chỉ ghi log; còn lại thoát ứng dụng.
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#elif UNITY_WEBGL
        Debug.Log("[QuitGame] WebGL khong ho tro thoat game.");
#else
        Application.Quit();
#endif
    }

    // ====================== Hộp thoại xác nhận ======================
    private void ShowConfirm()
    {
        if (isOpen) return;
        // Lần đầu: dựng giao diện xác nhận bằng code.
        if (root == null) BuildConfirmUI();
        if (root == null) { QuitNow(); return; }   // không có Canvas thì thoát luôn

        // Đánh dấu đang mở rồi chạy hiệu ứng mở (dừng hiệu ứng cũ nếu có).
        isOpen = true;
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(Animate(true));
    }

    // Ẩn hộp xác nhận thoát (có hiệu ứng).
    private void HideConfirm()
    {
        if (!isOpen) return;
        // Đánh dấu đã đóng, phát âm thanh rồi chạy hiệu ứng đóng (dừng hiệu ứng cũ nếu có).
        isOpen = false;
        PlaySfx();
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(Animate(false));
    }

    // Coroutine chạy hiệu ứng mở/đóng hộp xác nhận theo thời gian.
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
        float dur = 0.16f, t = 0f;
        float a0 = opening ? 0f : group.alpha, a1 = opening ? 1f : 0f;
        float s0 = opening ? 0.85f : panel.localScale.x, s1 = opening ? 1f : 0.9f;

        // Lặp mỗi khung hình cho đến khi hết thời lượng.
        while (t < dur)
        {
            // Tăng t theo thời gian thực (unscaled) để hiệu ứng vẫn chạy khi game tạm dừng.
            t += Time.unscaledDeltaTime;
            // k = tiến độ hiệu ứng từ 0 đến 1.
            float k = Mathf.Clamp01(t / dur);
            // Công thức ease-out: 1 - (1 - k)^2, chạy nhanh lúc đầu rồi chậm dần.
            k = 1f - (1f - k) * (1f - k);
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

    // Dựng giao diện hộp xác nhận thoát bằng code.
    private void BuildConfirmUI()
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
            Debug.LogError("[QuitGame] Khong tim thay Canvas trong scene!");
            return;
        }
        // Dùng Canvas gốc để hộp phủ toàn màn hình.
        canvas = canvas.rootCanvas;
        // Tạo sprite bo góc bằng code để dùng cho các khung.
        roundSprite = MakeRoundedSprite(64, 22);

        // Tạo root phủ toàn màn hình; CanvasGroup dùng để chỉnh độ mờ và chặn/cho phép bấm.
        root = NewRT("QuitConfirm_Root", canvas.transform);
        Stretch(root);
        group = root.gameObject.AddComponent<CanvasGroup>();

        // Nền tối: bấm ra ngoài = Ở lại
        var overlay = NewRT("Overlay", root);
        Stretch(overlay);
        var oImg = overlay.gameObject.AddComponent<Image>();
        oImg.color = overlayColor;
        var oBtn = overlay.gameObject.AddComponent<Button>();
        oBtn.transition = Selectable.Transition.None;
        oBtn.targetGraphic = oImg;
        oBtn.onClick.AddListener(HideConfirm);

        // Khung
        panel = NewRT("Panel", root);
        // Khung đặt giữa màn hình, kích thước cố định 860x480.
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(860, 480);
        panel.anchoredPosition = Vector2.zero;
        SetRounded(panel.gameObject.AddComponent<Image>(), borderColor);

        // Khung trong thụt vào 10px để lộ viền bên ngoài.
        var inner = NewRT("Inner", panel);
        inner.anchorMin = Vector2.zero; inner.anchorMax = Vector2.one;
        inner.offsetMin = new Vector2(10, 10); inner.offsetMax = new Vector2(-10, -10);
        SetRounded(inner.gameObject.AddComponent<Image>(), panelColor);

        // Tiêu đề
        var title = AddText(inner, confirmTitle, 56, FontStyle.Bold, titleColor, TextAnchor.MiddleCenter);
        title.rectTransform.anchorMin = new Vector2(0, 1);
        title.rectTransform.anchorMax = new Vector2(1, 1);
        title.rectTransform.pivot = new Vector2(0.5f, 1);
        title.rectTransform.sizeDelta = new Vector2(-40, 100);
        title.rectTransform.anchoredPosition = new Vector2(0, -30);

        // Nội dung
        var msg = AddText(inner, confirmMessage, 36, FontStyle.Normal, bodyColor, TextAnchor.MiddleCenter);
        msg.horizontalOverflow = HorizontalWrapMode.Wrap;
        msg.rectTransform.anchorMin = new Vector2(0, 0.5f);
        msg.rectTransform.anchorMax = new Vector2(1, 0.5f);
        msg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        msg.rectTransform.sizeDelta = new Vector2(-80, 130);
        msg.rectTransform.anchoredPosition = new Vector2(0, 10);

        // 2 nút
        // Nút Ở lại đóng hộp; nút Thoát (lambda) phát âm thanh rồi thoát ngay.
        BuildButton(inner, noLabel, noColor, new Vector2(-190, 70), HideConfirm);
        BuildButton(inner, yesLabel, yesColor, new Vector2(190, 70), () => { PlaySfx(); QuitNow(); });

        // Ẩn hộp cho đến khi cần hiện.
        root.gameObject.SetActive(false);
    }

    // Tạo một nút bấm với nhãn, màu, vị trí và hàm xử lý onClick.
    private void BuildButton(RectTransform parent, string label, Color color, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        // Tạo nút neo giữa cạnh dưới, lệch ngang theo pos.x và cách đáy 40.
        var rt = NewRT("Btn_" + label, parent);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(320, 110);
        rt.anchoredPosition = new Vector2(pos.x, 40);

        // Nền bo góc và Button có hiệu ứng đổi màu khi bấm (ColorTint).
        var img = rt.gameObject.AddComponent<Image>();
        SetRounded(img, color);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.ColorTint;
        btn.onClick.AddListener(onClick);

        // Thêm chữ nhãn phủ kín nút.
        var t = AddText(rt, label, 44, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        Stretch(t.rectTransform);
    }

    // ====================== Hàm hỗ trợ ======================
    private void PlaySfx()
    {
        if (string.IsNullOrEmpty(clickSfx) || AudioManager.Instance == null) return;
        AudioManager.Play(clickSfx);
    }

    // Gán sprite bo góc và màu cho Image.
    private void SetRounded(Image img, Color c)
    {
        img.sprite = roundSprite;
        img.type = Image.Type.Sliced;
        img.color = c;
    }

    // Lấy font dùng cho chữ, có phương án dự phòng nếu chưa gán.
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

    // Tạo một đối tượng Text với nội dung, cỡ chữ, kiểu, màu và căn lề cho trước; trả về Text.
    private Text AddText(RectTransform parent, string content, int size, FontStyle style, Color color, TextAnchor anchor)
    {
        // Tạo object chứa Text rồi cấu hình các thuộc tính.
        var rt = NewRT("Text", parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = GetFont();
        t.text = content;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = anchor;
        // Wrap: tự xuống dòng khi hết chiều rộng; Overflow dọc: không cắt chữ.
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        // Không nhận raycast để không cản việc bấm.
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

    // Kéo giãn RectTransform phủ kín toàn bộ phần tử cha.
    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    // Tạo sprite hình chữ nhật bo góc bằng code (size, radius).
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

    // Cho phép gắn thẳng lên sprite trong world (cần Collider2D + Physics 2D Raycaster + EventSystem).
    // Nếu object đã có component Button thì Button lo việc bấm, tránh bị gọi 2 lần.
    public void OnPointerClick(PointerEventData eventData)
    {
        // Nếu đã có Button xử lý việc bấm thì bỏ qua để không bị gọi 2 lần.
        if (quitButton != null) return;
        OnQuitPressed();
    }
}