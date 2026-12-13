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
    [SerializeField] protected Font font;
    [SerializeField] private string openSfx = "pause";
    [SerializeField] private string closeSfx = "resume";

    protected RectTransform root, panel, body;
    private CanvasGroup group;
    private Coroutine anim;
    private bool isOpen;

    public bool IsOpen => isOpen;
    public event Action Closed;

    // ----- Lớp con tùy chỉnh -----
    // Tiêu đề của panel, lớp con bắt buộc phải cung cấp.
    protected abstract string Title { get; }
    protected abstract void BuildBody(RectTransform body);
    protected virtual Vector2 AnchorMin => new Vector2(0.05f, 0.25f);
    protected virtual Vector2 AnchorMax => new Vector2(0.95f, 0.75f);
    protected virtual void OnOpening() { }
    protected virtual void OnClosed() { }

    public void SetFont(Font f) { if (f != null) font = f; }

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
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(Animate(true));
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
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(Animate(false));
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
        group.blocksRaycasts = opening;
        group.interactable = opening;

        // Chuẩn bị giá trị đầu/cuối của alpha và scale (khi đóng thì bắt đầu từ giá trị hiện tại)
        float dur = 0.18f, t = 0f;
        float a0 = opening ? 0f : group.alpha, a1 = opening ? 1f : 0f;
        float s0 = opening ? 0.88f : panel.localScale.x, s1 = opening ? 1f : 0.9f;

        // Mỗi frame tăng t cho tới khi hết thời lượng hiệu ứng
        while (t < dur)
        {
            // Dùng unscaledDeltaTime để hiệu ứng vẫn chạy khi game đang pause (timeScale = 0)
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            // Easing ease-out: 1-(1-k)^2 giúp lúc đầu nhanh, cuối chậm dần
            k = 1f - (1f - k) * (1f - k);
            // Lerp = nội suy từ giá trị đầu đến giá trị cuối theo tỉ lệ k (0..1)
            group.alpha = Mathf.Lerp(a0, a1, k);
            panel.localScale = Vector3.one * Mathf.Lerp(s0, s1, k);
            // yield return null: tạm dừng coroutine, chạy tiếp ở frame kế tiếp
            yield return null;
        }

        // Hết hiệu ứng: đặt đúng giá trị cuối để không bị lệch số
        group.alpha = a1;
        panel.localScale = Vector3.one * s1;
        // Nếu vừa đóng xong thì ẩn hẳn panel đi
        if (!opening) root.gameObject.SetActive(false);
        anim = null;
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
        group = root.gameObject.AddComponent<CanvasGroup>();

        // Nền tối - bấm ra ngoài để đóng
        var overlay = UIFactory.NewRT("Overlay", root);
        UIFactory.Stretch(overlay, Vector2.zero, Vector2.zero);
        var overlayImg = overlay.gameObject.AddComponent<Image>();
        overlayImg.color = UIFactory.Overlay;
        var overlayBtn = overlay.gameObject.AddComponent<Button>();
        overlayBtn.transition = Selectable.Transition.None;
        overlayBtn.targetGraphic = overlayImg;
        overlayBtn.onClick.AddListener(Close);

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
        var close = UIFactory.MakeButton(inner, "CloseButton", "X", UIFactory.Red, font, 48, Close);
        close.anchorMin = close.anchorMax = new Vector2(1, 1);
        close.pivot = new Vector2(1, 1);
        close.sizeDelta = new Vector2(88, 88);
        close.anchoredPosition = new Vector2(-18, -18);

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
        var c = GetComponentInParent<Canvas>();
        if (c != null) return c.rootCanvas;

        // Bỏ qua canvas của SceneLoader (nằm trong DontDestroyOnLoad)
        var scene = SceneManager.GetActiveScene();
        // Duyệt các Canvas trong scene, lấy Canvas gốc thuộc scene hiện tại
        foreach (var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (cv.gameObject.scene == scene && cv.isRootCanvas) return cv;
        }
        return null;
    }
}