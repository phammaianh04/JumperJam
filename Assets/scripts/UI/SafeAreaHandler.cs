using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public class SafeAreaHandler : MonoBehaviour
{
    private RectTransform panel;
    private Rect lastSafeArea = new Rect(0, 0, 0, 0);

    // Unity gọi 1 lần khi object được tạo; lấy RectTransform và áp vùng an toàn lần đầu.
    void Awake()
    {
        panel = GetComponent<RectTransform>();
        ApplySafeArea();
    }

    // Unity gọi mỗi frame; nếu vùng an toàn thay đổi thì áp dụng lại.
    void Update()
    {
        // Tự động cập nhật nếu xoay màn hình (ngang/dọc)
        Rect safeArea = Screen.safeArea;
        if (safeArea != lastSafeArea)
        {
            ApplySafeArea();
        }
    }

    // Thu hẹp RectTransform theo vùng an toàn của màn hình (tránh tai thỏ, góc bo).
    void ApplySafeArea()
    {
        Rect safeArea = Screen.safeArea;
        lastSafeArea = safeArea;

        // Chuyển đổi tọa độ pixel của màn hình sang tỉ lệ UI (Anchors)
        // anchorMin = góc dưới-trái, anchorMax = góc trên-phải của vùng an toàn (đang tính bằng pixel)
        Vector2 anchorMin = safeArea.position;
        Vector2 anchorMax = safeArea.position + safeArea.size;

        // Chia cho kích thước màn hình để đổi pixel thành tỉ lệ 0..1 dùng cho anchor
        anchorMin.x /= Screen.width;
        anchorMin.y /= Screen.height;
        anchorMax.x /= Screen.width;
        anchorMax.y /= Screen.height;

        // Gán anchor để RectTransform chỉ chiếm vùng an toàn
        panel.anchorMin = anchorMin;
        panel.anchorMax = anchorMax;
    }
}