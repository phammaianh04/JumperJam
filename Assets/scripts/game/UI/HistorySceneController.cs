using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>Điều khiển HistoryScene: dựng Canvas, mở HistoryPanel; đóng bảng = về menu.</summary>
public class HistorySceneController : MonoBehaviour
{
    [SerializeField] private Font font;
    [SerializeField] private string menuSceneName = "StartScene";

    // Unity tự gọi khi scene bắt đầu: dựng Canvas, mở HistoryPanel; đóng bảng thì về menu.
    private void Start()
    {
        // Đảm bảo thời gian chạy bình thường (scene trước có thể để timeScale = 0)
        Time.timeScale = 1f;
        var save = SaveManager.Instance;          // đảm bảo dữ liệu đã nạp

        // Bảo đảm scene có EventSystem và Canvas để UI hoạt động
        EnsureEventSystem();
        EnsureCanvas();

        // Gắn HistoryPanel lên chính GameObject này
        var panel = gameObject.AddComponent<HistoryPanel>();
        panel.SetFont(font);
        // Gắn sự kiện Closed bằng +=: khi đóng bảng (lambda) thì load scene menu
        panel.Closed += () => SceneLoader.Load(menuSceneName);
        // Mở bảng lịch sử
        panel.Open();
    }

    // Nếu scene chưa có Canvas thì tạo mới với cấu hình co giãn theo màn hình.
    private static void EnsureCanvas()
    {
        // Đã có Canvas thì dùng lại, không tạo thêm
        if (FindFirstObjectByType<Canvas>() != null) return;

        var go = new GameObject("HistoryCanvas");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // CanvasScaler co giãn UI theo độ phân giải tham chiếu 1080x1920
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        // GraphicRaycaster giúp Canvas nhận thao tác bấm
        go.AddComponent<GraphicRaycaster>();
    }

    // Nếu scene chưa có EventSystem thì tạo mới để UI nhận được thao tác bấm.
    private static void EnsureEventSystem()
    {
        // Đã có EventSystem thì không cần tạo thêm
        if (FindFirstObjectByType<EventSystem>() != null) return;

        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
// Dự án dùng Input System mới thì dùng module UI của nó, ngược lại dùng module cũ
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }
}