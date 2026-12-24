using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// [Template Method] Lớp cha cho mọi bảng (panel) popup: tự dựng overlay + khung + tiêu đề + nút X,
/// hiệu ứng mở/đóng, đóng bằng Esc / bấm ra ngoài. Lớp con chỉ cần viết BuildBody().
/// Dùng cho ModeSelectPanel, LevelSelectPanel, SettingsPanel (và sau này: lịch sử, kết quả...).
/// </summary>
public abstract class UIPanel : MonoBehaviour
{
    [SerializeField] protected Font font;                 // font chữ dùng cho tiêu đề và nội dung bảng
    [SerializeField] private string openSfx = "pause";    // tên âm thanh phát khi mở bảng
    [SerializeField] private string closeSfx = "resume";  // tên âm thanh phát khi đóng bảng

    protected RectTransform root, panel, body;            // gốc toàn màn hình, khung bảng chính, vùng nội dung cho lớp con
    private CanvasGroup canvasGroup;                      // điều khiển độ mờ (alpha) và bật/tắt chạm cho toàn bảng
    private Coroutine animationCoroutine;                 // lưu coroutine hiệu ứng mở/đóng đang chạy (để dừng nếu gọi lại)
    private bool isOpen;                                  // trạng thái bảng đang mở (true) hay đóng (false)

    public bool IsOpen => isOpen;                         // cho bên ngoài đọc xem bảng có đang mở không
    public event Action Closed;                           // [Observer] sự kiện bắn ra khi bảng vừa đóng

    // ----- Lớp con tùy chỉnh -----
    // Tiêu đề của panel, lớp con bắt buộc phải cung cấp.
    protected abstract string Title { get; }              // [Template Method] bắt buộc: lớp con trả về chữ tiêu đề
    protected abstract void BuildBody(RectTransform body); // [Template Method] bắt buộc: lớp con tự dựng các nút/nội dung bên trong
    protected virtual Vector2 AnchorMin => new Vector2(0.05f, 0.25f); // [Template Method] tùy chọn: góc neo dưới-trái của khung bảng
    protected virtual Vector2 AnchorMax => new Vector2(0.95f, 0.75f); // [Template Method] tùy chọn: góc neo trên-phải của khung bảng
    protected virtual void OnOpening() { }                // [Template Method] móc (hook): chạy ngay khi bảng chuẩn bị mở
    protected virtual void OnClosed() { }                 // [Template Method] móc (hook): chạy ngay khi bảng vừa đóng

    public void SetFont(Font customFont) { if (customFont != null) font = customFont; }

    // ====================== Mở / đóng ======================
    // Mở panel: dựng giao diện nếu chưa có rồi chạy hiệu ứng hiện ra.
    public void Open()
    {
        if (isOpen) return;
        // Nếu chưa dựng giao diện thì dựng lần đầu; dựng thất bại (không có Canvas) thì dừng
        if (root == null && !Build()) return;

        // Đánh dấu đang mở, phát âm thanh rồi gọi hook OnOpening cho lớp con
        isOpen = true;
        UIFactory.Sfx(openSfx);
        OnOpening();

        // Dừng hiệu ứng cũ (nếu còn chạy) rồi bắt đầu hiệu ứng mở
        if (animationCoroutine != null) StopCoroutine(animationCoroutine);
        animationCoroutine = StartCoroutine(Animate(true));
    }

    // Đóng panel bằng hiệu ứng ẩn đi.
    public void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        UIFactory.Sfx(closeSfx);
        OnClosed();
        // Báo cho bên ngoài biết đã đóng (?. = chỉ gọi khi có người đăng ký sự kiện)
        Closed?.Invoke();

        // Dừng hiệu ứng cũ (nếu còn chạy) rồi bắt đầu hiệu ứng đóng
        if (animationCoroutine != null) StopCoroutine(animationCoroutine);
        animationCoroutine = StartCoroutine(Animate(false));
    }

    // Unity gọi mỗi frame; kiểm tra phím/thao tác để cập nhật panel.
    private void Update()
    {
        if (!isOpen) return;
// Chọn đoạn code theo hệ thống input đang bật trong project (Input System mới hoặc Input cũ)
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
#endif
    }

    // Unity gọi khi object bị hủy; lớp con có thể ghi đè để dọn dẹp.
    protected virtual void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
    }

    // Coroutine chạy hiệu ứng mở/đóng panel (opening = true là mở, false là đóng).
    private IEnumerator Animate(bool opening)
    {
        // Khi mở: bật root lên và đưa lên trên cùng các UI khác
        if (opening)
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
        }
        // Chỉ cho bấm/tương tác khi panel đang mở
        canvasGroup.blocksRaycasts = opening;
        canvasGroup.interactable = opening;

        // Chuẩn bị giá trị đầu/cuối của alpha và scale (khi đóng thì bắt đầu từ giá trị hiện tại)
        float duration = 0.18f, elapsed = 0f;
        float startAlpha = opening ? 0f : canvasGroup.alpha, endAlpha = opening ? 1f : 0f;
        float startScale = opening ? 0.88f : panel.localScale.x, endScale = opening ? 1f : 0.9f;

        // Mỗi frame tăng elapsed cho tới khi hết thời lượng hiệu ứng
        while (elapsed < duration)
        {
            // Dùng unscaledDeltaTime để hiệu ứng vẫn chạy khi game đang pause (timeScale = 0)
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            // Easing ease-out: 1-(1-progress)^2 giúp lúc đầu nhanh, cuối chậm dần
            progress = 1f - (1f - progress) * (1f - progress);
            // Lerp = nội suy từ giá trị đầu đến giá trị cuối theo tỉ lệ progress (0..1)
            canvasGroup.alpha = Mathf.Lerp(startAlpha, endAlpha, progress);
            panel.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, progress);
            // yield return null: tạm dừng coroutine, chạy tiếp ở frame kế tiếp
            yield return null;
        }

        // Hết hiệu ứng: đặt đúng giá trị cuối để không bị lệch số
        canvasGroup.alpha = endAlpha;
        panel.localScale = Vector3.one * endScale;
        // Nếu vừa đóng xong thì ẩn hẳn panel đi
        if (!opening) root.gameObject.SetActive(false);
        animationCoroutine = null;
    }

    // ====================== Dựng khung ======================
    // Dựng toàn bộ khung giao diện panel bằng code; trả về true nếu dựng thành công.
    private bool Build()
    {
        // Bước 1: tìm Canvas để gắn panel vào
        Canvas canvas = FindCanvas();
        if (canvas == null)
        {
            Debug.LogError("[UIPanel] Khong tim thay Canvas trong scene!");
            return false;
        }

        // Bước 2: tạo root phủ toàn màn hình, kèm CanvasGroup để điều khiển alpha/tương tác
        root = UIFactory.NewRT(GetType().Name + "_Root", canvas.transform);
        UIFactory.Stretch(root, Vector2.zero, Vector2.zero);
        canvasGroup = root.gameObject.AddComponent<CanvasGroup>();

        // Nền tối - bấm ra ngoài để đóng
        var overlay = UIFactory.NewRT("Overlay", root);
        UIFactory.Stretch(overlay, Vector2.zero, Vector2.zero);
        var overlayImage = overlay.gameObject.AddComponent<Image>();
        overlayImage.color = UIFactory.Overlay;
        var overlayButton = overlay.gameObject.AddComponent<Button>();
        overlayButton.transition = Selectable.Transition.None;
        overlayButton.targetGraphic = overlayImage;
        overlayButton.onClick.AddListener(Close);

        // Khung viền + khung trong
        panel = UIFactory.NewRT("Panel", root);
        // Neo khung theo vùng AnchorMin/AnchorMax do lớp con quy định
        panel.anchorMin = AnchorMin;
        panel.anchorMax = AnchorMax;
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;
        UIFactory.AddImage(panel, UIFactory.Border);

        var inner = UIFactory.NewRT("Inner", panel);
        UIFactory.Stretch(inner, new Vector2(10, 10), new Vector2(-10, -10));
        UIFactory.AddImage(inner, UIFactory.Panel);

        // Tiêu đề
        var header = UIFactory.NewRT("Header", inner);
        UIFactory.TopStretch(header, 110f, -16f, 110f);
        UIFactory.AddText(header, Title, 54, FontStyle.Bold, UIFactory.Title, font);

        // Nút X
        var closeButton = UIFactory.MakeButton(inner, "CloseButton", "X", UIFactory.Red, font, 48, Close);
        closeButton.anchorMin = closeButton.anchorMax = new Vector2(1, 1);
        closeButton.pivot = new Vector2(1, 1);
        closeButton.sizeDelta = new Vector2(88, 88);
        closeButton.anchoredPosition = new Vector2(-18, -18);

        // Vùng nội dung cho lớp con
        body = UIFactory.NewRT("Body", inner);
        UIFactory.Stretch(body, new Vector2(30, 30), new Vector2(-30, -140));
        // Gọi lớp con để dựng nội dung bên trong vùng body
        BuildBody(body);

        // Ẩn sẵn, chỉ hiện khi gọi Open()
        root.gameObject.SetActive(false);
        return true;
    }

    // Tìm Canvas trong scene để gắn panel vào; trả về Canvas tìm được.
    private Canvas FindCanvas()
    {
        // Ưu tiên Canvas đang chứa panel này (nếu panel nằm dưới một Canvas)
        var parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas != null) return parentCanvas.rootCanvas;

        // Bỏ qua canvas của SceneLoader (nằm trong DontDestroyOnLoad)
        var scene = SceneManager.GetActiveScene();
        // Duyệt các Canvas trong scene, lấy Canvas gốc thuộc scene hiện tại
        foreach (var candidateCanvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (candidateCanvas.gameObject.scene == scene && candidateCanvas.isRootCanvas) return candidateCanvas;
        }
        return null;
    }
}