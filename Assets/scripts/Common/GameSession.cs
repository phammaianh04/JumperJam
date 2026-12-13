/// <summary>
/// Lưu "phiên chơi hiện tại" để truyền giữa các scene (StartScene -> GameScene).
/// GameScene chỉ cần đọc GameSession.Mode và GameSession.Level.
/// </summary>
public static class GameSession
{
    public const int TotalLevels = 30;

    public static GameMode Mode { get; private set; } = GameMode.Endless;
    public static int Level { get; private set; } = 0;   // 0 nếu Vô cực

    // Bắt đầu chế độ Vô cực (Level = 0) rồi chuyển sang scene chơi.
    public static void StartEndless(string gameScene)
    {
        Mode = GameMode.Endless;
        Level = 0;
        Begin(gameScene);
    }

    // Bắt đầu chế độ Qua màn với màn chỉ định (giới hạn 1..30) rồi chuyển sang scene chơi.
    public static void StartLevel(int level, string gameScene)
    {
        Mode = GameMode.Level;
        // Mathf.Clamp ép số màn nằm trong khoảng 1..TotalLevels.
        Level = UnityEngine.Mathf.Clamp(level, 1, TotalLevels);
        Begin(gameScene);
    }

    // Lưu chế độ chơi cuối cùng vào save rồi nạp scene chơi (có hiệu ứng mờ).
    private static void Begin(string gameScene)
    {
        // Ghi nhớ chế độ vừa chọn vào dữ liệu save.
        SaveManager.Instance.SetLastMode(Mode);
        // Chuyển sang scene chơi với hiệu ứng mờ dần.
        SceneLoader.Load(gameScene);
    }
}
