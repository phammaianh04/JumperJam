using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Điều phối GameScene (chỉ cần 1 GameObject "GameController" gắn script này + GameSprites):
///  - Đọc GameSession (Vô cực / Qua màn + số màn), dựng thế giới, mèo, HUD, các bảng.
///  - Tính điểm, độ cao, xu; thắng/thua; tạm dừng.
///  - Cuối ván: ghi kết quả + lịch sử qua SaveManager.AddRecord (tự cập nhật kỷ lục, sao, MỞ KHÓA MÀN SAU).
/// </summary>
public class GameManager : MonoBehaviour
{
    
    public static GameManager Instance { get; private set; }     // [Singleton] bản duy nhất điều phối toàn bộ ván chơi

    public enum State { Playing, Paused, Ended }                 // [State] 3 trạng thái ván chơi: đang chơi / tạm dừng / kết thúc

    [Header("Cài đặt")]
    [Tooltip("Font hỗ trợ tiếng Việt (để trống = font mặc định)")]
    [SerializeField] private Font font;
    [SerializeField] private string menuSceneName = "StartScene";

    [Header("Điều khiển")]
    [SerializeField] private bool useTilt = true;
    [Tooltip("Bật nếu nghiêng phải mà mèo đi trái")]
    [SerializeField] private bool invertTilt = false;
    [SerializeField] private float tiltSensitivity = 2.5f;

    public State CurrentState { get; private set; } = State.Playing; // [State] trạng thái hiện tại của ván chơi
    public GameMode Mode { get; private set; }                   // chế độ đang chơi (Vô cực / Qua màn)
    public int Level { get; private set; }                       // số màn hiện tại (1..30 khi Qua màn)
    public int Coins { get; private set; }                       // số xu đã nhặt trong ván này
    public int HeightM { get; private set; }                     // độ cao lớn nhất đạt được (tính bằng mét)
    // Điểm hiện tại = độ cao (m) + điểm thưởng nhặt được.
    public int Score { get { return HeightM + bonusScore; } }
    public WorldGenerator World { get; private set; }            // [Mediator] đối tượng sinh map, bục, quái và vật phẩm

    private GameSprites sprites;                                 // kho chứa toàn bộ hình ảnh (sprite) dùng trong màn chơi
    private PlayerController player;                             // [Mediator] nhân vật chú mèo
    private GameHUD hud;                                         // [Mediator] thanh hiển thị điểm, tim, xu trên màn hình
    private PausePanel pausePanel;                               // [Mediator] bảng tạm dừng
    private ResultPanel resultPanel;                             // [Mediator] bảng kết quả thắng/thua
    private HistoryPanel historyPanel;                           // [Mediator] bảng lịch sử chơi
    private Camera mainCamera;                                   // camera chính theo dõi chú mèo đi lên

    private int bonusScore, targetHeight, resumeFrame = -1;      // điểm thưởng nhặt đồ/đạp quái, độ cao đích (m), frame vừa bấm tiếp tục
    private float playTime, halfScreenWidth;                     // tổng thời gian đã chơi (giây) và nửa bề rộng màn hình
    private bool ended;                                          // cờ đánh dấu ván đã kết thúc (tránh gọi Finish 2 lần)
    private string gameSceneName;                                // tên scene gameplay hiện tại (dùng để chơi lại)

    // ====================== Khởi tạo ======================
    // Unity tự gọi 1 lần khi object được tạo: khởi tạo trạng thái game, camera, thế giới, người chơi và giao diện.
    private void Awake()
    {
        // Bước 1: đặt singleton, đưa game về tốc độ bình thường rồi nạp dữ liệu lưu
        Instance = this;
        Time.timeScale = 1f;
        var saveManager = SaveManager.Instance;                   // đảm bảo dữ liệu đã nạp

        // Bước 2: lấy GameSprites ở cùng object, không có thì tìm trong scene
        sprites = GetComponent<GameSprites>();
        if (sprites == null) sprites = FindFirstObjectByType<GameSprites>();
        mainCamera = Camera.main;
        // Thiếu sprite hoặc camera: báo lỗi, tắt script (enabled = false) rồi thoát
        if (sprites == null || sprites.idle == null || mainCamera == null)
        {
            Debug.LogError("[GameManager] Thieu GameSprites (chua gan hinh) hoac Main Camera. Dung menu Jumper Jam > Game > Them GameController vao scene.");
            enabled = false;
            return;
        }

        // Bước 3: đọc chế độ chơi và số màn từ GameSession (menu đã đặt trước)
        Mode = GameSession.Mode;
        Level = GameSession.Level;
        gameSceneName = SceneManager.GetActiveScene().name;
        // Chế độ Qua màn có độ cao đích; chế độ Vô cực không có đích nên = 0
        targetHeight = Mode == GameMode.Level ? GameConfig.TargetHeight(Level) : 0;

        // Bước 4: đưa camera về giữa màn hình
        mainCamera.transform.position = new Vector3(0f, 0f, mainCamera.transform.position.z);
        // halfScreenWidth = nửa bề rộng màn hình = nửa chiều cao camera × tỉ lệ khung hình
        halfScreenWidth = mainCamera.orthographicSize * mainCamera.aspect;
        // Mặt bục xuất phát nằm thấp hơn tâm màn hình (65% nửa chiều cao)
        float startSurface = -mainCamera.orthographicSize * 0.65f;

        // Thế giới + nhân vật
        World = new GameObject("World").AddComponent<WorldGenerator>();
        World.Init(sprites, Mode, Level, startSurface, halfScreenWidth);
        player = PlayerController.Create(sprites, 0f, World.OriginY, halfScreenWidth);
        // Truyền cấu hình điều khiển nghiêng điện thoại cho người chơi
        player.UseTilt = useTilt;
        player.InvertTilt = invertTilt;
        player.TiltSensitivity = tiltSensitivity;

        // HUD + các bảng
        hud = GameHUD.Create(font, sprites, Mode, Level, targetHeight, saveManager.Data.bestEndlessScore);
        // Toán tử += đăng ký hàm xử lý sự kiện: khi bấm nút tạm dừng trên HUD thì gọi Pause
        hud.PauseClicked += Pause;

        // Thêm component PausePanel vào chính GameController
        pausePanel = gameObject.AddComponent<PausePanel>();
        pausePanel.SetFont(font);
        // Đăng ký hàm xử lý cho các nút của bảng tạm dừng (Tiếp tục / Chơi lại / Về menu)
        pausePanel.Resumed += OnResumed;
        pausePanel.Restart += Restart;
        pausePanel.Menu += GoMenu;

        // Tương tự, thêm bảng kết quả và nối các nút Chơi lại / Màn tiếp / Menu
        resultPanel = gameObject.AddComponent<ResultPanel>();
        resultPanel.SetFont(font);
        resultPanel.Retry += Restart;
        resultPanel.Next += NextLevel;
        resultPanel.Menu += GoMenu;
        // Lambda () => ...: hàm ẩn danh, khi bấm nút Lịch sử thì mở bảng lịch sử (historyPanel được tạo ngay bên dưới, chỉ dùng khi bấm nút)
        resultPanel.History += () => historyPanel.Open();

        historyPanel = gameObject.AddComponent<HistoryPanel>();
        historyPanel.SetFont(font);

        // Sinh trước các bục quanh camera để ván vừa bắt đầu đã có sẵn thế giới
        World.Tick(mainCamera.transform.position.y, mainCamera.orthographicSize);
        // Chạy coroutine phát nhạc nền
        StartCoroutine(StartMusic());
    }

    // Coroutine khởi động nhạc nền của ván chơi (chạy qua StartCoroutine, có thể chờ vài khung hình).
    private IEnumerator StartMusic()
    {
        yield return null;                                  // chờ BackgroundManager chọn xong theme
        // Chưa có AudioManager thì kết thúc coroutine (yield break)
        if (AudioManager.Instance == null) yield break;
        // Lấy BackgroundManager để biết theme nền hiện tại
        var backgroundManager = FindFirstObjectByType<BackgroundManager>();
        // Nếu không có BackgroundManager thì dùng theme 0
        int theme = backgroundManager != null ? backgroundManager.CurrentTheme : 0;
        // Toán tử ?: lồng nhau: theme 2 = nhạc đêm, theme 3 = nhạc tuyết, còn lại = nhạc ngày
        string music = theme == 2 ? "bgm_gameplay_night" : theme == 3 ? "bgm_gameplay_snow" : "bgm_gameplay_day";
        // Phát nhạc nền, sau đó phát âm thanh bắt đầu
        AudioManager.Instance.PlayMusic(music);
        AudioManager.Play("start");
    }

    // Unity tự gọi khi object bị hủy: dọn dẹp, xóa Instance và khôi phục trạng thái thời gian.
    private void OnDestroy()
    {
        Time.timeScale = 1f;
        // Chỉ xóa Instance nếu nó đang trỏ tới chính object này
        if (Instance == this) Instance = null;
    }

    // ====================== Vòng lặp ======================
    // Unity tự gọi mỗi khung hình: cập nhật độ cao, kiểm tra thắng/thua và phím tạm dừng.
    private void Update()
    {
        if (CurrentState == State.Playing)
        {
            // Cộng dồn thời gian đã chơi
            playTime += Time.deltaTime;
            // Độ cao = độ cao lớn nhất người chơi từng đạt so với điểm xuất phát, làm tròn xuống; Max giúp độ cao không bao giờ giảm
            HeightM = Mathf.Max(HeightM, Mathf.FloorToInt((player.MaxY - World.OriginY) * GameConfig.UnitsToMeters));

            // Bấm phím tạm dừng thì Pause (bỏ qua khung hình vừa tiếp tục để Esc không mở lại bảng ngay)
            if (PausePressed() && Time.frameCount != resumeFrame) Pause();

            // Chế độ Qua màn: người chơi còn sống và đã chạm tới vạch đích thì thắng
            if (Mode == GameMode.Level && !player.IsDead && player.MaxY >= World.FinishY)
            {
                // Chốt độ cao bằng đúng độ cao đích
                HeightM = Mathf.Max(HeightM, targetHeight);
                Finish(true);
            }
        }

        // Tiến độ 0..1 tới đích (chế độ Vô cực không có đích nên = 0)
        float progress = targetHeight > 0 ? Mathf.Clamp01(HeightM / (float)targetHeight) : 0f;
        // Cập nhật giao diện HUD mỗi khung hình
        hud.Refresh(Score, HeightM, Coins, player.Hearts, progress, player.MagnetRemaining);
    }

    // Unity tự gọi sau Update mỗi khung hình: thường dùng để cập nhật camera bám theo người chơi.
    private void LateUpdate()
    {
        // Chưa khởi tạo xong thì bỏ qua
        if (mainCamera == null || player == null) return;

        // Người chơi còn sống thì camera mới đi theo
        if (!player.IsDead)
        {
            // currentCameraY = độ cao hiện tại của camera
            float currentCameraY = mainCamera.transform.position.y;
            // Độ cao mong muốn: bám theo người chơi nhưng dùng Max với currentCameraY nên camera chỉ đi lên, không tụt xuống
            float targetCameraY = Mathf.Max(currentCameraY, player.transform.position.y - 0.2f);
            // Lerp mượt với hệ số 1 - e^(-12·dt) để tốc độ bám không phụ thuộc FPS
            float nextCameraY = Mathf.Lerp(currentCameraY, targetCameraY, 1f - Mathf.Exp(-12f * Time.deltaTime));
            // Đặt vị trí camera mới (x = 0, giữ nguyên z)
            mainCamera.transform.position = new Vector3(0f, nextCameraY, mainCamera.transform.position.z);
        }
        // Luôn sinh thêm/dọn bục theo vùng camera đang nhìn thấy
        World.Tick(mainCamera.transform.position.y, mainCamera.orthographicSize);
    }

    // Trả về true nếu người chơi vừa bấm phím tạm dừng (hoặc nút Back trên điện thoại).
    private static bool PausePressed()
    {
#if ENABLE_INPUT_SYSTEM
        // Dùng Input System mới: đọc phím Esc qua Keyboard.current (có thể null nếu không có bàn phím)
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        // Dùng Input cũ: kiểm tra phím Esc vừa được nhấn
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    // Unity tự gọi khi ứng dụng bị tạm ngưng/quay lại (ví dụ thoát ra màn hình chính điện thoại): tự bật tạm dừng game.
    private void OnApplicationPause(bool paused)
    {
        if (paused) Pause();
    }

    // ====================== Điểm (PlayerController gọi) ======================
    // Cộng 1 xu và cộng điểm thưởng khi người chơi nhặt xu.
    public void AddCoin() { Coins++; bonusScore += GameConfig.CoinScore; }

    // Cộng điểm thưởng và hiện thông báo ngắn (toast) trên màn hình.
    public void AddBonus(int points, string toast)
    {
        bonusScore += points;
        if (!string.IsNullOrEmpty(toast)) hud.Toast(toast);
    }

    // Hiện một dòng thông báo ngắn trên HUD.
    public void Toast(string message) { hud.Toast(message); }

    // ====================== Tạm dừng ======================
    // Tạm dừng game và hiện menu tạm dừng.
    public void Pause()
    {
        // Chỉ tạm dừng khi đang chơi và người chơi còn sống
        if (CurrentState != State.Playing || player == null || player.IsDead) return;
        CurrentState = State.Paused;
        // timeScale = 0 làm đóng băng vật lý và mọi thứ tính theo thời gian
        Time.timeScale = 0f;
        // Hiện bảng tạm dừng
        pausePanel.Open();
    }

    // Được gọi khi người chơi tiếp tục chơi sau khi tạm dừng: trả game về trạng thái đang chơi.
    private void OnResumed()
    {
        // Chỉ xử lý nếu đang ở trạng thái tạm dừng
        if (CurrentState != State.Paused) return;
        CurrentState = State.Playing;
        Time.timeScale = 1f;
        resumeFrame = Time.frameCount;        // tránh Esc vừa đóng bảng lại mở lại ngay
    }

    // ====================== Kết thúc ván ======================
    // PlayerController gọi khi nhân vật chết: bắt đầu quy trình thua màn.
    public void OnPlayerDied()
    {
        if (!ended) StartCoroutine(LoseRoutine());
    }

    // Coroutine chờ một chút sau khi nhân vật chết rồi mới kết thúc ván (thua).
    private IEnumerator LoseRoutine()
    {
        yield return new WaitForSecondsRealtime(1.1f);
        Finish(false);
    }

    // Kết thúc ván chơi: win = true là thắng, false là thua; tính sao, lưu tiến trình và hiện màn hình kết quả.
    private void Finish(bool win)
    {
        // Chỉ kết thúc một lần, tránh bị gọi trùng
        if (ended) return;
        ended = true;
        CurrentState = State.Ended;
        // Trả tốc độ thời gian về bình thường
        Time.timeScale = 1f;

        var saveManager = SaveManager.Instance;
        bool levelMode = Mode == GameMode.Level;

        // Sao: 1 = qua màn; +1 nếu còn đủ tim; +1 nếu nhặt đủ tỉ lệ xu
        int stars = 0;
        if (win && levelMode)
        {
            stars = 1;
            if (player.Hearts >= GameConfig.Star2MinHearts) stars++;
            // Tỉ lệ xu nhặt được trên tổng xu có thể nhặt trong màn (nếu tổng = 0 thì coi như đạt 1)
            float ratio = World.CoinsToFinish > 0 ? Coins / (float)World.CoinsToFinish : 1f;
            if (ratio >= GameConfig.Star3CoinRatio) stars++;
        }

        // Tính trước khi ghi (AddRecord sẽ cập nhật kỷ lục / mở khóa)
        bool newBest = !levelMode && Score > saveManager.Data.bestEndlessScore;
        bool unlockedNext = win && levelMode && Level < GameSession.TotalLevels && !saveManager.IsLevelUnlocked(Level + 1);

        // Đóng gói kết quả ván chơi thành một bản ghi
        var record = GameRecord.Create(Mode, levelMode ? Level : 0, win && levelMode, Score, Coins, HeightM, stars, playTime);
        saveManager.AddRecord(record);                    // lưu kết quả + lịch sử + mở màn sau

        // Thắng: đóng băng nhân vật, phát nhạc và âm thanh chiến thắng
        if (win)
        {
            player.Freeze();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayMusic("jingle_victory", false);
            AudioManager.Play("level_up");
        }
        else
        {
            // Thua: dừng nhạc nền và phát âm thanh game over
            if (AudioManager.Instance != null) AudioManager.Instance.StopMusic();
            AudioManager.Play("game_over");
        }

        // Hiện bảng kết quả với dữ liệu vừa tính (object initializer)
        resultPanel.Show(new ResultData
        {
            mode = Mode,
            level = Level,
            // Chỉ tính là thắng khi đang ở chế độ Qua màn
            win = win && levelMode,
            score = Score,
            coins = Coins,
            height = HeightM,
            stars = stars,
            duration = playTime,
            newBest = newBest,
            bestScore = saveManager.Data.bestEndlessScore,
            unlockedNext = unlockedNext,
            // hasNext: còn màn kế tiếp để chơi hay không
            hasNext = levelMode && Level < GameSession.TotalLevels
        });
    }

    // ====================== Điều hướng ======================
    // Chơi lại màn/ván hiện tại bằng cách nạp lại scene.
    private void Restart()
    {
        // Qua màn thì nạp lại đúng màn này, Vô cực thì bắt đầu ván mới
        if (Mode == GameMode.Level) GameSession.StartLevel(Level, gameSceneName);
        else GameSession.StartEndless(gameSceneName);
    }

    // Chuyển sang màn kế tiếp rồi nạp lại scene.
    private void NextLevel()
    {
        // Mathf.Min giới hạn để không vượt quá màn cuối
        GameSession.StartLevel(Mathf.Min(Level + 1, GameSession.TotalLevels), gameSceneName);
    }

    // Quay về scene menu chính.
    private void GoMenu()
    {
        SceneLoader.Load(menuSceneName);
    }
}
