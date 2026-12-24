using System;
using System.IO;
using UnityEngine;

/// <summary>
/// [Singleton + Observer] Lưu/đọc tiến độ, lịch sử chơi, cài đặt ra file JSON.
/// - Tự tạo khi gọi SaveManager.Instance (không cần đặt vào scene).
/// - Các scene khác dùng: SaveManager.Instance.AddRecord(...) khi kết thúc ván chơi.
/// - UI lắng nghe SaveManager.DataChanged / SettingsChanged để cập nhật.
/// </summary>
public class SaveManager : MonoBehaviour
{
    private const string FileName = "jumperjam_save.json";        // tên file lưu dữ liệu dạng JSON
    private const int MaxHistory = 100;                           // số bản ghi lịch sử ván chơi lưu tối đa

    private static SaveManager instance;                          // [Singleton] bản duy nhất của SaveManager trong toàn game
    // Truy cập singleton; nếu chưa có thì tự tạo GameObject chứa SaveManager.
    public static SaveManager Instance
    {
        get
        {
            // Chưa có instance nào thì tạo mới.
            if (instance == null)
            {
                var saveObject = new GameObject("SaveManager");
                instance = saveObject.AddComponent<SaveManager>();   // Awake sẽ gán + load
            }
            return instance;
        }
    }

    public SaveData Data { get; private set; }                    // toàn bộ dữ liệu người chơi đang nạp trong RAM (sao, kỷ lục, âm lượng...)

    /// <summary>Bắn ra khi tiến độ / lịch sử thay đổi.</summary>
    public static event Action DataChanged;                       // [Observer] sự kiện báo cho UI cập nhật khi có dữ liệu ván mới
    /// <summary>Bắn ra khi chỉnh âm lượng.</summary>
    public static event Action SettingsChanged;                   // [Observer] sự kiện báo cho AudioManager cập nhật khi chỉnh cài đặt

    // Đường dẫn đầy đủ tới file save JSON trong thư mục dữ liệu của ứng dụng.
    private string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    // Unity tự gọi khi object được tạo: giữ 1 bản duy nhất, không bị hủy khi đổi scene, rồi đọc dữ liệu.
    private void Awake()
    {
        // Nếu đã có bản khác thì hủy bản thừa này (chỉ giữ 1 singleton) rồi thoát.
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        // Gán bản này làm instance duy nhất.
        instance = this;
        // Giữ object không bị hủy khi đổi scene.
        DontDestroyOnLoad(gameObject);
        // Đọc dữ liệu từ file ngay khi khởi tạo.
        Load();
    }

    // ====================== Đọc / ghi ======================
    // Đọc file save JSON; nếu chưa có/lỗi thì tạo dữ liệu mới và sửa các trường bị thiếu.
    public void Load()
    {
        // Bước 1: xóa dữ liệu cũ trong bộ nhớ rồi thử đọc file.
        Data = null;
        try
        {
            // Nếu file tồn tại thì đọc chữ và chuyển JSON thành đối tượng SaveData.
            if (File.Exists(FilePath))
                Data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
        }
        catch (Exception exception)
        {
            // Đọc lỗi thì chỉ cảnh báo; Data vẫn null nên bên dưới sẽ tạo dữ liệu mới.
            Debug.LogWarning("[SaveManager] Doc file loi, tao du lieu moi: " + exception.Message);
        }

        // Bước 2: chưa có dữ liệu thì tạo SaveData mặc định.
        if (Data == null) Data = new SaveData();
        // Bước 3: nếu mảng sao thiếu hoặc sai độ dài (vd đổi số màn) thì tạo mảng mới đúng kích thước.
        if (Data.levelStars == null || Data.levelStars.Length != GameSession.TotalLevels)
        {
            var resizedStars = new int[GameSession.TotalLevels];
            // Chép các giá trị cũ sang mảng mới (lấy độ dài nhỏ hơn để không bị tràn).
            if (Data.levelStars != null)
                Array.Copy(Data.levelStars, resizedStars, Mathf.Min(Data.levelStars.Length, resizedStars.Length));
            Data.levelStars = resizedStars;
        }
        // Bước 4: đảm bảo danh sách lịch sử không bị null.
        if (Data.history == null) Data.history = new System.Collections.Generic.List<GameRecord>();
    }

    // Ghi dữ liệu hiện tại ra file JSON (báo lỗi nếu ghi thất bại).
    public void Save()
    {
        // Ghi JSON (true = định dạng dễ đọc) ra file; try/catch để lỗi ghi không làm sập game.
        try { File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true)); }
        catch (Exception exception) { Debug.LogError("[SaveManager] Luu that bai: " + exception.Message); }
    }

    // Unity tự gọi khi app bị tạm dừng (mobile): lưu dữ liệu để khỏi mất.
    private void OnApplicationPause(bool paused) { if (paused) Save(); }
    // Unity tự gọi khi thoát game: lưu dữ liệu lần cuối.
    private void OnApplicationQuit() { Save(); }

    // ====================== Logic tiến độ màn chơi ======================
    // Trả về số sao (0..3) của màn chơi; màn không hợp lệ trả về 0.
    public int GetStars(int level)
    {
        // Màn ngoài phạm vi 1..30 thì không có sao.
        if (level < 1 || level > GameSession.TotalLevels) return 0;
        // Mảng đếm từ 0 nên màn n nằm ở chỉ số n-1.
        return Data.levelStars[level - 1];
    }

    /// <summary>Màn 1 luôn mở; màn n mở khi đã qua màn n-1.</summary>
    public bool IsLevelUnlocked(int level)
    {
        if (level < 1 || level > GameSession.TotalLevels) return false;
        // Màn 1 luôn mở; màn khác mở khi màn trước (chỉ số level-2) có ít nhất 1 sao.
        return level == 1 || Data.levelStars[level - 2] > 0;
    }

    // Tính tổng số sao đạt được ở tất cả các màn.
    public int TotalStars()
    {
        int totalStars = 0;
        // Cộng dồn số sao của từng màn.
        foreach (int starCount in Data.levelStars) totalStars += starCount;
        return totalStars;
    }

    // Đếm số màn đã được mở khóa.
    public int UnlockedCount()
    {
        int unlockedCount = 0;
        // Duyệt từng màn, màn nào đã mở khóa thì tăng biến đếm.
        for (int i = 1; i <= GameSession.TotalLevels; i++) if (IsLevelUnlocked(i)) unlockedCount++;
        return unlockedCount;
    }

    /// <summary>Màn tiếp theo cần chơi (màn mở đầu tiên chưa qua). Qua hết thì trả về màn cuối.</summary>
    public int NextLevel()
    {
        for (int i = 1; i <= GameSession.TotalLevels; i++)
            // Tìm màn đầu tiên đã mở khóa nhưng chưa có sao (chưa qua).
            if (IsLevelUnlocked(i) && Data.levelStars[i - 1] == 0) return i;
        return GameSession.TotalLevels;
    }

    // ====================== Kết quả + lịch sử ======================
    /// <summary>
    /// Gọi khi kết thúc 1 ván (thắng hoặc thua). Tự cập nhật kỷ lục / sao / mở khóa và ghi lịch sử.
    /// </summary>
    public void AddRecord(GameRecord record)
    {
        // Bản ghi rỗng thì bỏ qua.
        if (record == null) return;

        // Chế độ Vô cực: cập nhật kỷ lục điểm và độ cao (lấy giá trị lớn hơn).
        if (record.Mode == GameMode.Endless)
        {
            Data.bestEndlessScore = Mathf.Max(Data.bestEndlessScore, record.score);
            Data.bestEndlessHeight = Mathf.Max(Data.bestEndlessHeight, record.height);
        }
        // Chế độ Qua màn: chỉ khi thắng và số màn hợp lệ mới ghi nhận sao.
        else if (record.win && record.level >= 1 && record.level <= GameSession.TotalLevels)
        {
            // Ép số sao vào khoảng 1..3 (thắng thì tối thiểu 1 sao).
            int stars = Mathf.Clamp(record.stars, 1, 3);
            record.stars = stars;
            // Chỉ nâng số sao, không bao giờ giảm so với kỷ lục cũ.
            Data.levelStars[record.level - 1] = Mathf.Max(Data.levelStars[record.level - 1], stars);
        }

        // Cộng xu thu được (không cho âm) vào tổng xu.
        Data.totalCoins += Mathf.Max(0, record.coins);

        // Chèn vào đầu danh sách để ván mới nhất nằm trên cùng.
        Data.history.Insert(0, record);
        // Nếu vượt số lượng tối đa thì cắt bỏ các bản ghi cũ nhất ở cuối.
        if (Data.history.Count > MaxHistory)
            Data.history.RemoveRange(MaxHistory, Data.history.Count - MaxHistory);

        // Lưu dữ liệu ra file.
        Save();
        // ?.Invoke() chỉ gọi sự kiện nếu đang có nơi đăng ký, tránh lỗi null.
        DataChanged?.Invoke();
    }

    // Xóa toàn bộ lịch sử chơi, lưu lại và báo cho UI cập nhật.
    public void ClearHistory()
    {
        Data.history.Clear();
        Save();
        DataChanged?.Invoke();
    }

    // ====================== Cài đặt ======================
    // Ghi nhớ chế độ chơi lần cuối (chưa lưu ra file ngay).
    public void SetLastMode(GameMode mode) { Data.lastMode = (int)mode; }

    // Đặt âm lượng nhạc (giới hạn 0..1) và báo cho các nơi lắng nghe.
    public void SetMusicVolume(float volume)
    {
        // Clamp01 ép giá trị vào khoảng 0..1.
        Data.musicVolume = Mathf.Clamp01(volume);
        // Báo cho các nơi đang lắng nghe (vd AudioManager) cập nhật.
        SettingsChanged?.Invoke();
    }

    // Đặt âm lượng hiệu ứng (giới hạn 0..1) và báo cho các nơi lắng nghe.
    public void SetSfxVolume(float volume)
    {
        // Clamp01 ép giá trị vào khoảng 0..1.
        Data.sfxVolume = Mathf.Clamp01(volume);
        SettingsChanged?.Invoke();
    }
    
    // Bật/tắt điều khiển bằng nghiêng thiết bị và báo cho các nơi lắng nghe.
    public void SetTiltEnabled(bool isEnabled)
    {
        Data.tiltEnabled = isEnabled;
        SettingsChanged?.Invoke();
    }
}
