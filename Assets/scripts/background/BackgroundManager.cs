using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Nền động nhiều lớp (parallax) cho GameScene.
///  - Chọn theme theo GameSession: Qua màn = 6 màn / theme (30 màn = 5 theme), Vô cực = ngẫu nhiên.
///  - Trời trượt xuống chậm khi camera leo cao; núi/mặt đất trôi nhanh hơn; mây trôi ngang;
///    đảo nổi lơ lửng lên xuống; mặt trăng nhấp nhô. Mây và đảo tự quay vòng -> leo vô tận.
///  - Tự dựng bằng code dưới Camera, không cần tạo prefab. Chỉ cần gắn script + gán danh sách theme.
/// </summary>
public class BackgroundManager : MonoBehaviour
{
    [Header("Danh sách theme (thứ tự: bg1 -> bg5)")]
    [SerializeField] private BackgroundTheme[] themes;
    [Tooltip("Số màn dùng chung 1 theme (30 màn / 5 theme = 6)")]
    [SerializeField, Min(1)] private int levelsPerTheme = 6;
    [Tooltip("Chế độ Vô cực: -1 = ngẫu nhiên mỗi ván, 0..n = cố định theme đó")]
    [SerializeField] private int endlessTheme = -1;

    [Header("Camera & hiển thị")]
    [Tooltip("Để trống = Camera.main (phải là Orthographic)")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private bool useUnscaledTime = false;
    [Tooltip("Nền phải thấp hơn mọi vật thể trong game (nhân vật, bục... có Order >= 0)")]
    [SerializeField] private int baseSortingOrder = -100;
    [Tooltip("Phóng nền to hơn một chút để lúc lắc nhẹ không lộ mép")]
    [SerializeField] private float overscan = 1.04f;
    [SerializeField] private float cameraDepth = 10f;

    [Header("Xem thử khi chưa có gameplay")]
    [Tooltip("Tự 'leo' với tốc độ này (đơn vị/giây) để thấy parallax. Khi camera đã di chuyển thật thì đặt về 0.")]
    [SerializeField] private float previewClimbSpeed = 0f;
    [Tooltip("Nhấn phím N để đổi sang theme kế tiếp (chỉ để test)")]
    [SerializeField] private bool debugKeys = true;

    private Camera cam;
    private Transform root;
    private readonly List<BgElement> elements = new List<BgElement>();
    private int themeIndex = -1;
    private float camStartY, time, previewClimb, lastAspect, lastSize;

    public int ThemeCount => themes != null ? themes.Length : 0;
    public int CurrentTheme => themeIndex;

    // ====================== Vòng đời ======================
    // Unity gọi 1 lần trước frame đầu tiên; khởi tạo và dựng nền theme đầu tiên.
    private void Start()
    {
        // Dùng camera được gán sẵn, nếu không có thì lấy Camera.main (toán tử ?:)
        cam = targetCamera != null ? targetCamera : Camera.main;
        // Không có camera thì báo lỗi và tắt script
        if (cam == null)
        {
            Debug.LogError("[BackgroundManager] Khong tim thay Camera (gan tag MainCamera hoac keo camera vao o Target Camera).");
            enabled = false;
            return;
        }
        // Cảnh báo nếu camera không phải Orthographic
        if (!cam.orthographic)
            Debug.LogWarning("[BackgroundManager] Camera nen la Orthographic (2D) de nen hien thi dung.");

        // Ghi nhớ độ cao camera lúc đầu để tính "độ cao đã leo"
        camStartY = cam.transform.position.y;

        // Chọn theme (theo màn chơi hoặc ngẫu nhiên); không có theme nào thì báo lỗi và tắt script
        int index = PickThemeIndex();
        if (index < 0)
        {
            Debug.LogError("[BackgroundManager] Chua co theme nao. Dung menu Jumper Jam > Background > 1 roi 2.");
            enabled = false;
            return;
        }
        // Dựng nền cho theme đã chọn
        Build(index);
    }

    // Unity gọi khi object bị hủy; dọn các phần tử nền.
    private void OnDestroy()
    {
        ClearElements();
    }

    // Unity gọi mỗi frame; (chỉ để test) nhấn phím N để đổi sang theme kế tiếp.
    private void Update()
    {
        // Chỉ xử lý phím test khi bật debugKeys
        if (!debugKeys) return;

        bool pressed = false;
// Chọn đoạn code theo hệ thống input đang bật trong project
#if ENABLE_INPUT_SYSTEM
        // Input System mới (mặc định của Unity 6)
        if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame) pressed = true;
#elif ENABLE_LEGACY_INPUT_MANAGER
        // Input Manager cũ
        if (Input.GetKeyDown(KeyCode.N)) pressed = true;
#endif
        // Nhấn N thì chuyển sang theme kế tiếp
        if (pressed) NextTheme();
    }

    // Unity gọi sau Update; cập nhật nền theo độ cao leo của camera/người chơi.
    private void LateUpdate()
    {
        // Chưa có camera hoặc chưa dựng nền thì không làm gì
        if (cam == null || root == null) return;

        // Đổi tỉ lệ màn hình / zoom camera -> dựng lại cho vừa
        if (Mathf.Abs(cam.aspect - lastAspect) > 0.001f || Mathf.Abs(cam.orthographicSize - lastSize) > 0.001f)
            Build(themeIndex);

        // Dùng thời gian không bị ảnh hưởng bởi timeScale nếu useUnscaledTime = true
        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        time += dt;
        // Chế độ xem thử: tự cộng dồn độ cao leo giả
        if (previewClimbSpeed != 0f) previewClimb += previewClimbSpeed * dt;

        // "Độ cao đã leo" = camera đã đi lên bao nhiêu (đơn vị world)
        float climb = Mathf.Max(0f, cam.transform.position.y - camStartY) + previewClimb;

        // Cập nhật chuyển động từng phần tử nền
        for (int i = 0; i < elements.Count; i++)
            elements[i].Tick(time, dt, climb);
    }

    // ====================== API ======================
    // Đặt theme nền theo chỉ số index và dựng lại nền.
    public void SetTheme(int index)
    {
        // Không có theme nào thì bỏ qua
        if (ThemeCount == 0) return;
        Build(index);
    }

    // Chuyển sang theme nền kế tiếp.
    [ContextMenu("Theme kế tiếp")]
    public void NextTheme()
    {
        if (ThemeCount == 0) return;
        // (themeIndex + 1) % ThemeCount: sau theme cuối thì quay về theme đầu
        Build((themeIndex + 1) % ThemeCount);
    }

    /// <summary>Gọi khi bắt đầu ván mới nếu camera được đưa về vị trí đầu.</summary>
    public void ResetClimb()
    {
        // Lấy độ cao camera hiện tại làm mốc 0 mới và xóa độ leo xem thử
        if (cam != null) camStartY = cam.transform.position.y;
        previewClimb = 0f;
    }

    // ====================== Chọn theme ======================
    // Chọn chỉ số theme để dùng; trả về index được chọn.
    private int PickThemeIndex()
    {
        // Không có theme thì trả về -1
        if (themes == null || themes.Length == 0) return -1;

        // Chế độ Qua màn: chỉ số theme = (số màn - 1) / số màn mỗi theme
        if (GameSession.Mode == GameMode.Level)
        {
            int idx = (Mathf.Max(1, GameSession.Level) - 1) / Mathf.Max(1, levelsPerTheme);
            // Kẹp chỉ số trong khoảng hợp lệ của mảng themes
            return Mathf.Clamp(idx, 0, themes.Length - 1);
        }

        // Chế độ Vô cực: có chỉ định theme cố định thì dùng, không thì chọn ngẫu nhiên
        if (endlessTheme >= 0) return Mathf.Min(endlessTheme, themes.Length - 1);
        return Random.Range(0, themes.Length);
    }

    // ====================== Dựng nền ======================
    // Xóa toàn bộ phần tử nền hiện có.
    private void ClearElements()
    {
        // Hủy từng phần tử rồi xóa danh sách
        foreach (var e in elements) e.Destroy();
        elements.Clear();
        // Hủy GameObject gốc chứa toàn bộ nền
        if (root != null) Destroy(root.gameObject);
        root = null;
    }

    // Dựng toàn bộ nền (trời, lớp, mặt trăng, mây, đảo) cho theme có chỉ số index.
    private void Build(int index)
    {
        // Bước 1: xóa nền cũ trước khi dựng lại
        ClearElements();
        if (themes == null || themes.Length == 0 || cam == null) return;

        // Bước 2: chọn theme (kẹp chỉ số) và kiểm tra theme có sprite trời
        themeIndex = Mathf.Clamp(index, 0, themes.Length - 1);
        BackgroundTheme th = themes[themeIndex];
        if (th == null || th.sky == null)
        {
            Debug.LogError($"[BackgroundManager] Theme #{themeIndex} chua co sprite Sky.");
            return;
        }

        // H, W = chiều cao/rộng vùng nhìn thấy của camera (đơn vị world)
        float H = cam.orthographicSize * 2f;
        float W = H * cam.aspect;
        lastAspect = cam.aspect;
        lastSize = cam.orthographicSize;

        // Khung ảnh gốc (396x1240) được phóng cho vừa chiều rộng màn hình (hoặc phủ kín chiều cao)
        Sprite sky = th.sky;
        float ppu = sky.pixelsPerUnit;
        float fw = sky.rect.width / ppu;
        float fh = sky.rect.height / ppu;
        // Hệ số phóng: đủ để ảnh trời phủ kín cả chiều rộng lẫn chiều cao màn hình, nhân thêm overscan
        float s = Mathf.Max(W / fw, H / fh) * overscan;
        float frameH = fh * s;
        float extra = Mathf.Max(0f, frameH - H);                       // phần trời có thể trượt để lộ ra
        Vector2 frameCenter = new Vector2(0f, -H * 0.5f + frameH * 0.5f); // đáy khung = đáy màn hình lúc đầu

        // Gói thông số khung nhìn để truyền cho các phần tử nền
        var view = new BgView { Width = W, Height = H, Scale = s, FramePx = sky.rect.size };
        // m = độ mạnh chuyển động của theme
        float m = th.motionStrength;

        // Tạo object gốc làm con của camera để nền luôn đi theo camera, đặt cách camera cameraDepth
        root = new GameObject("BackgroundRoot").transform;
        root.SetParent(cam.transform, false);
        root.localPosition = new Vector3(0f, 0f, cameraDepth);

        // 1) Trời
        elements.Add(new FrameLayerElement(root, "Sky", sky, baseSortingOrder, view,
                                           frameCenter, th.skyParallax, extra, 0f, 0f));

        // 2) Mặt trăng / mặt trời
        if (th.celestial != null)
        {
            // Đổi anchor (0..1) thành tọa độ world: (anchor - 0.5) * kích thước màn hình
            Vector2 pos = new Vector2((th.celestialAnchor.x - 0.5f) * W, (th.celestialAnchor.y - 0.5f) * H);
            elements.Add(new CelestialElement(root, "Celestial", th.celestial, baseSortingOrder + 5,
                                              s * th.celestialScale, pos, H, m));
        }

        // 3) Núi / mặt đất / torii
        // Mỗi lớp trong theme tạo một FrameLayerElement; bỏ qua lớp thiếu sprite
        foreach (var layer in th.layers)
        {
            if (layer == null || layer.sprite == null) continue;
            // Độ lắc ngang = % chiều rộng màn hình * độ mạnh chuyển động m
            elements.Add(new FrameLayerElement(root, layer.name, layer.sprite, baseSortingOrder + layer.order,
                                               view, frameCenter, layer.parallax, float.MaxValue,
                                               W * layer.swayPercent * 0.01f * m, layer.swayPeriod));
        }

        // 4) Mây
        BuildClouds(th, view, m);

        // 5) Đảo nổi
        BuildIslands(th, view, m);
    }

    private struct CloudSrc
    {
        public Sprite sprite;
        public HalfCut cut;
    }

    // Tạo các đám mây của theme theo kích thước màn hình v và hệ số m.
    private void BuildClouds(BackgroundTheme th, BgView v, float m)
    {
        // Gom mây nguyên vẹn + mây nửa (sẽ được ghép đối xứng)
        var pool = new List<CloudSrc>();
        if (th.clouds != null)
            foreach (var sp in th.clouds)
                if (sp != null) pool.Add(new CloudSrc { sprite = sp, cut = HalfCut.None });
        if (th.halfClouds != null)
            foreach (var h in th.halfClouds)
                if (h != null && h.sprite != null) pool.Add(new CloudSrc { sprite = h.sprite, cut = h.cut });

        // n = tổng số loại mây; không có mây thì thoát
        int n = pool.Count;
        if (n == 0 || th.cloudCount <= 0) return;

        // Bắt đầu từ vị trí ngẫu nhiên trong pool để mỗi ván có mây khác nhau
        int start = Random.Range(0, n);
        // dir: +1 là trôi sang phải, -1 là trôi sang trái
        float dir = th.cloudsMoveRight ? 1f : -1f;

        for (int i = 0; i < th.cloudCount; i++)
        {
            // Lấy sprite lần lượt theo vòng tròn: (start + i) % n
            CloudSrc src = pool[(start + i) % n];

            float depth = Random.value;   // 0 = xa (nhỏ, chậm), 1 = gần (to, nhanh)
            // Scale theo độ sâu (Lerp giữa nhỏ và lớn) rồi giới hạn bằng FitScale; mây nửa có bề rộng nhân 2 vì được ghép đối xứng
            float scale = FitScale(src.sprite, v.Scale * Mathf.Lerp(th.cloudScale.x, th.cloudScale.y, depth),
                                   th.cloudMaxWidth * v.Width, v.Height, src.cut != HalfCut.None ? 2f : 1f);

            // Thông số chuyển động: mây xa parallax thấp và trôi chậm, mây gần thì ngược lại
            var p = new FloatParams
            {
                parallax = Mathf.Lerp(0.12f, 0.4f, depth),
                drift = dir * v.Width * 0.01f * Mathf.Lerp(th.cloudDrift.x, th.cloudDrift.y, depth) * Random.Range(0.85f, 1.15f),
                bobAmp = v.Height * 0.004f * m,
                bobPeriod = Random.Range(5f, 8f)
            };

            // Vị trí ban đầu: y rải đều từ đáy đến đỉnh màn hình (cộng ngẫu nhiên), x ngẫu nhiên
            float y0 = Mathf.Lerp(-v.Height * 0.5f, v.Height * 0.5f, (i + Random.value * 0.7f) / th.cloudCount);
            float x0 = Random.Range(-0.45f, 0.45f) * v.Width;
            // Thứ tự vẽ: mây gần vẽ phía trước mây xa
            int order = baseSortingOrder + 10 + Mathf.RoundToInt(depth * 10f);

            // Tạo phần tử mây, lật ngang ngẫu nhiên (Random.value < 0.5f) cho đa dạng
            var el = new FloatingElement(root, "Cloud_" + i, src.sprite, order, scale, v, p, x0, y0,
                                         Random.value < 0.5f, src.cut);
            // Mây xa hơi trong hơn (alpha 0.8), mây gần đậm hơn (alpha 1)
            el.SetAlpha(Mathf.Lerp(0.8f, 1f, depth));
            elements.Add(el);
        }
    }

    // Tạo các đảo nổi của theme theo kích thước màn hình v và hệ số m.
    private void BuildIslands(BackgroundTheme th, BgView v, float m)
    {
        // Số sprite đảo có sẵn (0 nếu danh sách null)
        int n = th.islands != null ? th.islands.Count : 0;
        if (n == 0 || th.islandCount <= 0) return;

        // Bắt đầu từ vị trí ngẫu nhiên trong danh sách đảo
        int start = Random.Range(0, n);

        for (int i = 0; i < th.islandCount; i++)
        {
            // Lấy sprite đảo lần lượt theo vòng tròn: (start + i) % n
            Sprite sp = th.islands[(start + i) % n];
            if (sp == null) continue;

            // depth ngẫu nhiên: 0 = xa, 1 = gần
            float depth = Random.value;
            // Scale theo độ sâu, giới hạn để đảo không vượt kích thước tối đa
            float scale = FitScale(sp, v.Scale * Mathf.Lerp(th.islandScale.x, th.islandScale.y, depth),
                                   th.islandMaxWidth * v.Width, th.islandMaxHeight * v.Height);

            // Thông số lơ lửng: parallax, lên xuống (bob), lắc ngang (sway) và nghiêng nhẹ (rotDeg)
            var p = new FloatParams
            {
                parallax = Mathf.Lerp(0.3f, 0.55f, depth),
                bobAmp = v.Height * Random.Range(0.008f, 0.016f) * m,
                bobPeriod = Random.Range(3.5f, 6f),
                swayAmp = v.Width * Random.Range(0.005f, 0.012f) * m,
                swayPeriod = Random.Range(5f, 9f),
                rotDeg = Random.Range(0.5f, 1.2f) * m
            };

            // Vị trí ban đầu: y rải đều theo chiều dọc (cộng ngẫu nhiên), x ngẫu nhiên
            float y0 = Mathf.Lerp(-v.Height * 0.5f, v.Height * 0.5f, (i + Random.value * 0.6f) / th.islandCount);
            float x0 = Random.Range(-0.4f, 0.4f) * v.Width;

            // Tạo đảo nổi, lật ngang ngẫu nhiên rồi thêm vào danh sách
            elements.Add(new FloatingElement(root, "Island_" + i, sp, baseSortingOrder + 30, scale, v, p, x0, y0,
                                             Random.value < 0.5f));
        }
    }

    /// <summary>Giới hạn cỡ để sprite không vượt quá maxW x maxH (đơn vị world).</summary>
    private static float FitScale(Sprite sp, float wanted, float maxW, float maxH, float widthMul = 1f)
    {
        // Kích thước thật của sprite theo đơn vị world (pixel / pixelsPerUnit)
        float w = sp.rect.width / sp.pixelsPerUnit * widthMul;
        float h = sp.rect.height / sp.pixelsPerUnit;
        // Lấy scale nhỏ nhất trong: scale mong muốn, vừa bề rộng tối đa, vừa chiều cao tối đa
        return Mathf.Min(wanted, maxW / w, maxH / h);
    }
}