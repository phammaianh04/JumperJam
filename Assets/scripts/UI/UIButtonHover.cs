using UnityEngine;
using UnityEngine.EventSystems;

public class UIButtonHover : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [Header("Phóng to / nổi lên")]
    [SerializeField] private float hoverScale = 1.08f;
    [SerializeField] private float pressScale = 0.95f;
    [Tooltip("Sprite trong world: ~0.1 | UI trong Canvas: ~6")]
    [SerializeField] private float hoverLift = 0f;
    [SerializeField] private float speed = 14f;

    [Header("Âm thanh (để trống nếu không dùng)")]
    [SerializeField] private string hoverSfx = "";
    [SerializeField] private string clickSfx = "";

    [Header("Debug")]
    [SerializeField] private bool debugLog = true;

    private Vector3 baseScale, basePos, targetScale, targetPos;
    private bool hovering;

    // Ghi log thông điệp để gỡ lỗi.
    void Log(string msg)
    {
        if (debugLog) Debug.Log($"[Hover:{name}] {msg}", this);
    }

    // Unity gọi khi component được bật; đăng ký/khởi tạo trạng thái nút.
    void OnEnable()
    {
        // Lưu scale/vị trí gốc làm mốc để hiệu ứng hover quay về
        baseScale = transform.localScale;
        basePos = transform.localPosition;
        targetScale = baseScale;
        targetPos = basePos;
        hovering = false;
        Log("OnEnable - script dang chay");
    }

    // Unity gọi 1 lần trước frame đầu tiên; (khi bật debugLog) kiểm tra EventSystem/Canvas/Collider/Raycaster và báo lỗi nếu thiếu.
    void Start()
    {
        // Chỉ chạy các bước kiểm tra cấu hình khi bật debugLog
        if (!debugLog) return;

        // 1) EventSystem
        var es = EventSystem.current;
        if (es == null)
        {
            Debug.LogError($"[Hover:{name}] KHONG co EventSystem trong scene! (Hierarchy > chuot phai > UI > Event System)", this);
        }
        else
        {
            Log("EventSystem OK, input module = " + (es.currentInputModule != null ? es.currentInputModule.GetType().Name : "NULL"));
        }

        // 2) Nut la UI hay world?
        var rt = transform as RectTransform;
        var canvas = GetComponentInParent<Canvas>();
        // Có RectTransform và nằm trong Canvas thì đây là nút UI
        if (rt != null && canvas != null)
        {
            Log("Day la nut UI trong Canvas (" + canvas.renderMode + ")");
            if (canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>() == null)
                Debug.LogError($"[Hover:{name}] Canvas thieu GraphicRaycaster!", this);
            var g = GetComponent<UnityEngine.UI.Graphic>();
            if (g == null) Debug.LogError($"[Hover:{name}] Nut UI khong co Image/Text -> khong nhan chuot!", this);
            else if (!g.raycastTarget) Debug.LogError($"[Hover:{name}] Image dang TAT 'Raycast Target'!", this);
        }
        else
        {
            Log("Day la nut sprite trong WORLD");
            // Nút trong world cần có Collider để nhận chuột
            if (GetComponent<Collider2D>() == null && GetComponent<Collider>() == null)
                Debug.LogError($"[Hover:{name}] Thieu Collider2D (BoxCollider2D)!", this);
            // Camera chính cần Physics Raycaster thì EventSystem mới bắt được click vào sprite
            var cam = Camera.main;
            if (cam == null)
                Debug.LogError("[Hover] Khong tim thay Main Camera (Tag = MainCamera)!", this);
            else if (cam.GetComponent<Physics2DRaycaster>() == null && cam.GetComponent<PhysicsRaycaster>() == null)
                Debug.LogError("[Hover] Main Camera thieu 'Physics 2D Raycaster'! (Add Component tren camera)", this);
        }
    }

    // Unity gọi khi component bị tắt; khôi phục trạng thái ban đầu của nút.
    void OnDisable()
    {
        transform.localScale = baseScale;
        transform.localPosition = basePos;
    }

    // Unity gọi mỗi frame; cập nhật hiệu ứng hover/nhấn của nút.
    void Update()
    {
        // Công thức làm mượt không phụ thuộc framerate: t = 1 - e^(-speed * dt)
        float t = 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime);
        // Lerp: mỗi frame tiến gần dần đến scale/vị trí đích
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, t);
        transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, t);
    }

    // Gọi khi con trỏ chuột đi vào vùng nút (bắt đầu hover).
    public void OnPointerEnter(PointerEventData e)
    {
        Log("OnPointerEnter (chuot vao)");
        hovering = true;
        // Khi hover: phóng to và nhấc nút lên một chút
        targetScale = baseScale * hoverScale;
        targetPos = basePos + Vector3.up * hoverLift;
        // Nếu có đặt âm thanh hover thì phát
        if (!string.IsNullOrEmpty(hoverSfx)) AudioManager.Play(hoverSfx);
    }

    // Gọi khi con trỏ chuột rời khỏi vùng nút (kết thúc hover).
    public void OnPointerExit(PointerEventData e)
    {
        Log("OnPointerExit (chuot ra)");
        hovering = false;
        targetScale = baseScale;
        targetPos = basePos;
    }

    // Gọi khi người dùng nhấn xuống nút.
    public void OnPointerDown(PointerEventData e)
    {
        Log("OnPointerDown (bam xuong)");
        // Khi nhấn: thu nhỏ nút lại, đưa về vị trí gốc
        targetScale = baseScale * pressScale;
        targetPos = basePos;
        if (!string.IsNullOrEmpty(clickSfx)) AudioManager.Play(clickSfx);
    }

    // Gọi khi người dùng thả nút ra.
    public void OnPointerUp(PointerEventData e)
    {
        Log("OnPointerUp (nha chuot)");
        // Thả chuột: nếu con trỏ vẫn nằm trên nút thì về trạng thái hover, không thì về trạng thái gốc
        targetScale = hovering ? baseScale * hoverScale : baseScale;
        targetPos = hovering ? basePos + Vector3.up * hoverLift : basePos;
    }
}