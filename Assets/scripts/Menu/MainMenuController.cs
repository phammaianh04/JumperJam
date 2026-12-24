using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Điều phối menu chính ở StartScene:
///  - Bắt đầu     : vào thẳng chế độ đã chơi gần nhất (Vô cực, hoặc màn tiếp theo nếu là Qua màn)
///  - Chọn chế độ : mở ModeSelectPanel -> Vô cực vào chơi / Qua màn mở LevelSelectPanel
///  - Cài đặt     : mở SettingsPanel (bảng âm lượng)
/// Nút Thoát game vẫn do QuitGameButton có sẵn xử lý.
///
/// Cách dùng: tạo GameObject rỗng "MainMenu" trong StartScene, gắn script này,
/// kéo 3 GameObject nút vào các ô tương ứng. Các panel tự được thêm vào GameObject này.
/// </summary>
public class MainMenuController : MonoBehaviour
{
    [Header("Nút (GameObject sprite có BoxCollider2D)")]
    [SerializeField] private GameObject startButton;      // nut_bat_dau_0
    [SerializeField] private GameObject modeButton;       // nut_chon_che_do_nhan_0
    [SerializeField] private GameObject settingsButton;   // (tùy chọn) nút cài đặt

    [Header("Scene")]
    [SerializeField] private string gameSceneName = "GameScene"; // tên scene gameplay sẽ chuyển sang khi bấm chơi

    [Header("Font hỗ trợ tiếng Việt (tùy chọn)")]
    [SerializeField] private Font font;                          // font truyền xuống cho tất cả các bảng popup

    private ModeSelectPanel modePanel;                           // [Mediator] bảng chọn chế độ (Vô cực / Qua màn / Lịch sử)
    private LevelSelectPanel levelPanel;                         // [Mediator] bảng chọn màn chơi (1..30)
    private SettingsPanel settingsPanel;                         // [Mediator] bảng cài đặt âm lượng & nghiêng điện thoại
    private HistoryPanel historyPanel;                           // [Mediator] bảng xem lịch sử các ván đã chơi

    // Cho biết có panel nào (chế độ, màn, cài đặt, lịch sử) đang mở không; true thì chặn bấm nút menu.
    private bool AnyPanelOpen =>
        modePanel.IsOpen || levelPanel.IsOpen || settingsPanel.IsOpen || historyPanel.IsOpen;

    // Unity tự gọi 1 lần khi object được tạo: tải dữ liệu, tạo các panel, đăng ký sự kiện và gắn xử lý bấm cho các nút.
    private void Awake()
    {
        var _ = SaveManager.Instance;   // đảm bảo dữ liệu đã được tải
        // Bước 1: đảm bảo camera có Physics2DRaycaster để bấm được vào sprite 2D.
        EnsurePhysics2DRaycaster();

        // Bước 2: lấy (hoặc tự thêm) các panel vào GameObject này.
        modePanel = GetOrAdd<ModeSelectPanel>();
        levelPanel = GetOrAdd<LevelSelectPanel>();
        settingsPanel = GetOrAdd<SettingsPanel>();
        historyPanel = GetOrAdd<HistoryPanel>();

        // Bước 3: đăng ký (+=) lắng nghe sự kiện do các panel phát ra.
        modePanel.ModeChosen += OnModeChosen;
        modePanel.HistoryChosen += OnHistoryChosen;
        levelPanel.LevelChosen += OnLevelChosen;

        // Điều kiện cho phép bấm nút: không có panel nào đang mở và không đang chuyển scene.
        System.Func<bool> canClick = () => !AnyPanelOpen && !SceneLoader.IsLoading;
        // Bước 4: gắn xử lý bấm cho từng nút; () => ... là hàm ẩn danh (lambda) chạy khi bấm.
        SpriteButton.Attach(startButton, OnStartClicked, canClick);
        SpriteButton.Attach(modeButton, () => modePanel.Open(), canClick);
        SpriteButton.Attach(settingsButton, () => settingsPanel.Open(), canClick);
    }

    // Unity tự gọi khi object bị hủy: hủy đăng ký các sự kiện để tránh rò rỉ/lỗi.
    private void OnDestroy()
    {
        // Nếu panel còn tồn tại thì hủy đăng ký (-=) các sự kiện đã đăng ký ở Awake.
        if (modePanel != null)
        {
            modePanel.ModeChosen -= OnModeChosen;
            modePanel.HistoryChosen -= OnHistoryChosen;
        }
        if (levelPanel != null) levelPanel.LevelChosen -= OnLevelChosen;
    }

    // ====================== Xử lý nút ======================
    private void OnStartClicked()
    {
        var saveManager = SaveManager.Instance;
        // Nếu chế độ chơi gần nhất là Qua màn thì vào màn kế tiếp, ngược lại vào chế độ Vô cực.
        if ((GameMode)saveManager.Data.lastMode == GameMode.Level)
            GameSession.StartLevel(saveManager.NextLevel(), gameSceneName);
        else
            GameSession.StartEndless(gameSceneName);
    }

    // Xử lý khi người chơi chọn chế độ: Vô cực thì vào chơi luôn, Qua màn thì mở bảng chọn màn.
    private void OnModeChosen(GameMode mode)
    {
        modePanel.Close();
        // Vô cực: vào chơi ngay; Qua màn: mở bảng chọn màn.
        if (mode == GameMode.Endless) GameSession.StartEndless(gameSceneName);
        else levelPanel.Open();
    }

    // Xử lý khi bấm nút Lịch sử: đóng bảng chọn chế độ và mở bảng lịch sử.
    private void OnHistoryChosen()
    {
        modePanel.Close();
        historyPanel.Open();
    }

    // Xử lý khi chọn một màn: đóng bảng chọn màn và bắt đầu chơi màn đó.
    private void OnLevelChosen(int level)
    {
        levelPanel.Close();
        GameSession.StartLevel(level, gameSceneName);
    }

    // ====================== Hỗ trợ ======================
    private T GetOrAdd<T>() where T : UIPanel
    {
        // Tìm component T trên object này; chưa có thì thêm mới.
        var panel = GetComponent<T>();
        if (panel == null) panel = gameObject.AddComponent<T>();
        // Truyền font hỗ trợ tiếng Việt cho panel.
        panel.SetFont(font);
        return panel;
    }

    // Đảm bảo camera chính có Physics2DRaycaster để bấm được vào sprite trong thế giới 2D.
    private static void EnsurePhysics2DRaycaster()
    {
        var mainCamera = Camera.main;
        // Nếu có camera chính mà chưa gắn Physics2DRaycaster thì thêm vào.
        if (mainCamera != null && mainCamera.GetComponent<Physics2DRaycaster>() == null)
            mainCamera.gameObject.AddComponent<Physics2DRaycaster>();
    }
}
