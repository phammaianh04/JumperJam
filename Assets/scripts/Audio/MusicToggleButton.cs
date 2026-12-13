using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Nút bật/tắt nhạc nền. Gắn vào nút (Image trong Canvas, hoặc SpriteRenderer có Collider2D).
/// Kéo sprite "nhạc bật" và "nhạc tắt" vào 2 ô trong Inspector.
/// </summary>
public class MusicToggleButton : MonoBehaviour, IPointerClickHandler
{
    [Header("Hình nút")]
    [SerializeField] private Sprite iconOn;    // nut_nhac_bat
    [SerializeField] private Sprite iconOff;   // nut_nhac_tat

    [Header("Tự tìm nếu để trống")]
    [SerializeField] private Image uiImage;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Âm thanh khi bấm (để trống nếu không dùng)")]
    [SerializeField] private string clickSfx = "click";

    // Unity tự gọi khi object được tạo: tự tìm Image/SpriteRenderer nếu chưa gán.
    void Awake()
    {
        // Chưa gán Image thì tự tìm trên chính object này.
        if (uiImage == null) uiImage = GetComponent<Image>();
        // Tương tự với SpriteRenderer.
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
    }

    // Unity tự gọi trước khung hình đầu tiên: cập nhật icon theo trạng thái nhạc.
    void Start()
    {
        // Start chạy sau khi AudioManager đã Awake -> đọc đúng trạng thái đã lưu
        Refresh();
    }

    // Unity tự gọi mỗi khi object được bật: cập nhật lại icon.
    void OnEnable() => Refresh();

    // Được gọi khi người chơi bấm vào nút: đổi bật/tắt nhạc.
    public void OnPointerClick(PointerEventData eventData) => Toggle();

    // Đảo bật/tắt nhạc nền, cập nhật icon và phát âm thanh bấm nút.
    public void Toggle()
    {
        // Không có AudioManager trong scene thì cảnh báo và dừng.
        if (AudioManager.Instance == null)
        {
            Debug.LogWarning("[MusicToggle] Scene chua co AudioManager!");
            return;
        }

        // Đảo trạng thái tắt/bật nhạc nền.
        AudioManager.Instance.ToggleMusicMute();
        // Đổi icon theo trạng thái mới.
        Refresh();

        // Có tên âm thanh bấm nút thì phát tiếng bấm.
        if (!string.IsNullOrEmpty(clickSfx)) AudioManager.Play(clickSfx);
    }

    // Đổi hình nút theo trạng thái nhạc đang bật hay tắt.
    private void Refresh()
    {
        // Nhạc đang bật nếu chưa có AudioManager hoặc nhạc chưa bị tắt.
        bool musicOn = AudioManager.Instance == null || !AudioManager.Instance.MusicMuted;
        // Chọn icon: bật -> iconOn, tắt -> iconOff (toán tử ? :).
        Sprite s = musicOn ? iconOn : iconOff;
        // Chưa gán sprite thì giữ nguyên hình hiện tại.
        if (s == null) return;
        // Gán hình cho nút UI (nếu có).
        if (uiImage != null) uiImage.sprite = s;
        // Gán hình cho SpriteRenderer (nếu có).
        if (spriteRenderer != null) spriteRenderer.sprite = s;
    }
}