using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [Singleton] Chuyển scene có hiệu ứng mờ dần (fade out -> load -> fade in).
/// Tự tạo khi gọi, không cần đặt vào scene:  SceneLoader.Load("GameScene");
/// </summary>
public class SceneLoader : MonoBehaviour
{
    private static SceneLoader instance;
    // Truy cập singleton; nếu chưa có thì tự tạo GameObject chứa SceneLoader.
    public static SceneLoader Instance
    {
        get
        {
            // Chưa có thì tạo GameObject mới và gắn SceneLoader (Awake sẽ gán instance).
            if (instance == null)
            {
                var go = new GameObject("SceneLoader");
                instance = go.AddComponent<SceneLoader>();
            }
            return instance;
        }
    }

    public static bool IsLoading { get; private set; }
    /// <summary>Bắn ra ngay trước khi bắt đầu chuyển scene (tên scene đích).</summary>
    public static event Action<string> SceneLoading;

    [SerializeField] private float fadeTime = 0.35f;
    private CanvasGroup group;

    // Chuyển sang scene có tên chỉ định (có hiệu ứng mờ dần).
    public static void Load(string sceneName) { Instance.StartLoad(sceneName); }
    // Nạp lại scene đang chạy.
    public static void Reload() { Instance.StartLoad(SceneManager.GetActiveScene().name); }

    // Unity tự gọi khi object được tạo: giữ 1 bản duy nhất, không bị hủy khi đổi scene, dựng lớp phủ đen.
    private void Awake()
    {
        // Nếu đã có bản khác thì hủy bản thừa này rồi thoát.
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        // Giữ object không bị hủy khi đổi scene.
        DontDestroyOnLoad(gameObject);
        // Dựng lớp phủ đen dùng cho hiệu ứng mờ.
        BuildOverlay();
    }

    // Tạo Canvas + ảnh đen toàn màn hình (alpha = 0) dùng làm hiệu ứng mờ.
    private void BuildOverlay()
    {
        // Tạo GameObject Canvas làm con của loader.
        var canvasGO = new GameObject("FadeCanvas", typeof(RectTransform));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.AddComponent<Canvas>();
        // ScreenSpaceOverlay: vẽ đè lên toàn màn hình.
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // sortingOrder rất lớn để lớp phủ nằm trên mọi UI khác.
        canvas.sortingOrder = 32000;
        // CanvasGroup điều khiển độ trong suốt chung; ban đầu trong suốt (0) và không chặn chạm.
        group = canvasGO.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        // Tạo ảnh đen và giãn kín toàn canvas.
        var imgRT = UIFactory.NewRT("Black", canvasGO.transform);
        UIFactory.Stretch(imgRT, Vector2.zero, Vector2.zero);
        var img = imgRT.gameObject.AddComponent<Image>();
        img.color = Color.black;
        // Ảnh nhận raycast; chỉ thực sự chặn chạm khi group.blocksRaycasts = true.
        img.raycastTarget = true;
    }

    // Kiểm tra scene hợp lệ và chưa đang chuyển scene, rồi chạy coroutine nạp scene.
    private void StartLoad(string sceneName)
    {
        // Đang chuyển scene thì bỏ qua yêu cầu mới.
        if (IsLoading) return;
        // Scene chưa thêm vào Build Settings thì báo lỗi và dừng.
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[SceneLoader] Scene '{sceneName}' chua co trong Build Profiles / Build Settings (File > Build Profiles > Scene List).");
            return;
        }
        // Chạy LoadRoutine dưới dạng coroutine.
        StartCoroutine(LoadRoutine(sceneName));
    }

    // Coroutine: mờ dần -> nạp scene bất đồng bộ -> mờ sáng lại.
    private IEnumerator LoadRoutine(string sceneName)
    {
        // Đánh dấu đang chuyển scene và báo cho các nơi lắng nghe.
        IsLoading = true;
        SceneLoading?.Invoke(sceneName);
        // Chặn chạm của người chơi trong lúc chuyển.
        group.blocksRaycasts = true;

        // Bước 1: mờ dần sang đen (yield return = chờ Fade chạy xong).
        yield return Fade(0f, 1f);

        // Bước 2: đặt lại timeScale phòng khi game đang tạm dừng (timeScale = 0).
        Time.timeScale = 1f;
        // Nạp scene bất đồng bộ.
        var op = SceneManager.LoadSceneAsync(sceneName);
        // Chưa cho kích hoạt scene mới ngay, đợi tải xong đã.
        op.allowSceneActivation = false;
        // Tiến độ dừng ở 0.9 khi tải xong; yield return null = chờ sang khung hình kế.
        while (op.progress < 0.9f) yield return null;
        // Cho phép kích hoạt scene mới.
        op.allowSceneActivation = true;
        // Chờ scene kích hoạt xong.
        while (!op.isDone) yield return null;
        // Chờ thêm 1 khung hình cho scene mới ổn định.
        yield return null;

        // Bước 3: sáng dần lại (alpha 1 -> 0).
        yield return Fade(1f, 0f);

        // Bước 4: mở lại chạm và đánh dấu đã chuyển xong.
        group.blocksRaycasts = false;
        IsLoading = false;
    }

    // Coroutine: đổi độ trong suốt của lớp phủ từ `from` đến `to` trong fadeTime giây.
    private IEnumerator Fade(float from, float to)
    {
        // t là thời gian đã trôi qua.
        float t = 0f;
        while (t < fadeTime)
        {
            // Dùng unscaledDeltaTime để hiệu ứng vẫn chạy khi timeScale = 0.
            t += Time.unscaledDeltaTime;
            // Lerp nội suy độ trong suốt; t / fadeTime là tỉ lệ 0..1 (Clamp01 giới hạn trong khoảng đó).
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / fadeTime));
            // Chờ sang khung hình kế tiếp.
            yield return null;
        }
        // Đặt đúng giá trị cuối để tránh sai số.
        group.alpha = to;
    }
}
