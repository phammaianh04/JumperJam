using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Công cụ trong Editor: quét Assets/08_background/bgX_* và tự tạo BackgroundTheme (tự gắn sprite theo tên file).
/// Phải nằm trong thư mục tên "Editor".
///
/// Xử lý sprite bị cắt (đã đo trực tiếp từng ảnh):
///  - HalfLeftClouds : mây chỉ có nửa, mép phẳng bên TRÁI -> tự lật đối xứng ghép thành mây đầy đủ khi chạy.
///  - Excluded       : mây/đảo bị cắt hỏng (mép mờ hoặc mất quá nhiều) -> không đưa vào theme.
///  File ảnh gốc vẫn giữ nguyên trong project, chỉ không được dùng.
/// </summary>
public static class BackgroundThemeBuilder
{
    private const string RootFolder = "Assets/08_background";
    private const string ThemeFolder = "Assets/08_background/Themes";

    // Khóa = "tên thư mục bg" + "/" + "tên file không đuôi"
    private static readonly HashSet<string> HalfLeftClouds = new HashSet<string>
    {
        "bg1_ngay_dao_xanh/may_1", "bg1_ngay_dao_xanh/may_4", "bg1_ngay_dao_xanh/may_5",
        "bg2_hoang_hon/may_1",
        "bg3_dem_trang/may_1",
        "bg4_tuyet_nui_bang/may_2", "bg4_tuyet_nui_bang/may_4", "bg4_tuyet_nui_bang/may_5", "bg4_tuyet_nui_bang/may_6",
        "bg5_anh_dao_nhat_ban/may_2", "bg5_anh_dao_nhat_ban/may_3",
    };

    private static readonly HashSet<string> Excluded = new HashSet<string>
    {
        // mây cắt mờ ở mép phải / hình dạng méo: ghép đối xứng sẽ lộ đường nối
        "bg1_ngay_dao_xanh/may_3", "bg1_ngay_dao_xanh/may_6",
        "bg2_hoang_hon/may_3", "bg2_hoang_hon/may_4",
        "bg3_dem_trang/may_3",
        "bg4_tuyet_nui_bang/may_7",
        // đảo bị cắt mất một bên: lật đối xứng sẽ ra "đảo sinh đôi" hoặc dẹt
        "bg1_ngay_dao_xanh/dao_1",
        "bg3_dem_trang/dao_1", "bg3_dem_trang/dao_3",
        "bg4_tuyet_nui_bang/dao_2", "bg4_tuyet_nui_bang/dao_3", "bg4_tuyet_nui_bang/dao_4",
        "bg5_anh_dao_nhat_ban/dao_3",
    };

    // Menu Editor: tự động tạo các asset BackgroundTheme từ các thư mục ảnh.
    [MenuItem("Jumper Jam/Background/1. Tạo Theme từ thư mục 08_background")]
    public static void BuildThemes()
    {
        // Không có thư mục gốc thì báo lỗi và dừng
        if (!AssetDatabase.IsValidFolder(RootFolder))
        {
            Debug.LogError($"[BackgroundBuilder] Khong tim thay thu muc {RootFolder}");
            return;
        }
        // Tạo thư mục Themes nếu chưa có
        if (!AssetDatabase.IsValidFolder(ThemeFolder))
            AssetDatabase.CreateFolder(RootFolder, "Themes");

        // Lấy các thư mục con bắt đầu bằng "bg", sắp xếp theo tên (f => ... là lambda)
        var folders = AssetDatabase.GetSubFolders(RootFolder)
            .Where(f => Path.GetFileName(f).StartsWith("bg"))
            .OrderBy(f => f)
            .ToArray();

        // Tạo/cập nhật theme cho từng thư mục
        foreach (var folder in folders) BuildOne(folder);

        // Lưu asset và làm mới Project window
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[BackgroundBuilder] Da tao/cap nhat {folders.Length} theme trong {ThemeFolder}");
    }

    // Tạo một BackgroundTheme từ thư mục ảnh folder.
    private static void BuildOne(string folder)
    {
        // key = tên thư mục (vd bg1_...), assetPath = đường dẫn file theme
        string key = Path.GetFileName(folder);
        string assetPath = $"{ThemeFolder}/Theme_{key}.asset";

        // Nạp theme cũ nếu đã có, chưa có thì tạo mới
        var theme = AssetDatabase.LoadAssetAtPath<BackgroundTheme>(assetPath);
        bool isNew = theme == null;
        if (isNew) theme = ScriptableObject.CreateInstance<BackgroundTheme>();

        // Làm mới danh sách sprite (giữ nguyên các thông số chỉnh tay khác nếu theme đã có)
        theme.themeName = key;
        theme.sky = null;
        theme.celestial = null;
        theme.layers.Clear();
        theme.clouds.Clear();
        theme.halfClouds.Clear();
        theme.islands.Clear();

        // Quét mọi Texture2D trong thư mục để phân loại sprite
        int skipped = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (file == "goc_phong_to_4x") continue;      // ảnh ghép sẵn, không dùng

            // Lấy sprite lớn nhất trong file ảnh
            Sprite sp = LoadLargestSprite(path);
            if (sp == null) continue;

            // id dạng "thư mục/tên file" để tra trong các danh sách đặc biệt
            string id = key + "/" + file;
            // Sprite nằm trong danh sách loại trừ thì bỏ qua và đếm lại
            if (Excluded.Contains(id)) { skipped++; continue; }

            // Phân loại sprite theo tên/đường dẫn: trời, mây, đảo, mặt trăng/mặt trời, còn lại là lớp nền
            if (file == "sky_gradient") theme.sky = sp;
            else if (path.Contains("/may/"))
            {
                // Mây chỉ có nửa thì lưu kèm HalfCut.Left để ghép đối xứng khi chạy, còn lại là mây nguyên
                if (HalfLeftClouds.Contains(id))
                    theme.halfClouds.Add(new BackgroundTheme.HalfSprite { sprite = sp, cut = HalfCut.Left });
                else
                    theme.clouds.Add(sp);
            }
            else if (path.Contains("/dao_noi/")) theme.islands.Add(sp);
            else if (file == "trang" || file == "mat_trang" || file == "mat_troi") theme.celestial = sp;
            else theme.layers.Add(MakeLayer(file, sp));
        }

        // Sắp xếp các danh sách theo tên/order cho thứ tự ổn định (OrderBy + ToList)
        theme.clouds = theme.clouds.OrderBy(s => s.name).ToList();
        theme.halfClouds = theme.halfClouds.OrderBy(h => h.sprite.name).ToList();
        theme.islands = theme.islands.OrderBy(s => s.name).ToList();
        theme.layers = theme.layers.OrderBy(l => l.order).ToList();

        // Ít kiểu sprite thì giảm số lượng để khỏi lặp lại quá nhiều
        int cloudPool = theme.clouds.Count + theme.halfClouds.Count;
        // Số mây = 2 lần số loại mây, kẹp trong khoảng 3..7; không có mây thì bằng 0
        theme.cloudCount = cloudPool == 0 ? 0 : Mathf.Clamp(cloudPool * 2, 3, 7);
        // Số đảo: 0 nếu không có, 4 nếu có từ 3 loại trở lên, ngược lại là 2
        theme.islandCount = theme.islands.Count == 0 ? 0 : (theme.islands.Count >= 3 ? 4 : 2);

        // Asset mới thì tạo file, đã có thì chỉ đánh dấu thay đổi để Unity lưu lại
        if (isNew) AssetDatabase.CreateAsset(theme, assetPath);
        else EditorUtility.SetDirty(theme);

        Debug.Log($"[BackgroundBuilder] {key}: {theme.clouds.Count} may nguyen + {theme.halfClouds.Count} may nua (ghep doi xung), " +
                  $"{theme.islands.Count} dao, bo qua {skipped} sprite bi cat hong.");

        // Cảnh báo nếu thiếu sprite trời
        if (theme.sky == null)
            Debug.LogWarning($"[BackgroundBuilder] {key}: khong thay sky_gradient. Kiem tra Texture Type = Sprite.");
    }

    // Tạo một FrameLayer từ file ảnh và sprite cho trước; trả về layer.
    private static BackgroundTheme.FrameLayer MakeLayer(string file, Sprite sp)
    {
        // Tạo lớp với giá trị mặc định
        var l = new BackgroundTheme.FrameLayer { name = file, sprite = sp, parallax = 0.3f, order = 40, swayPercent = 0.8f };

        // Quy ước tên file: layer{thứ tự}_{tên}.png
        //   layer04_nui_xa   -> order 4  (nằm SAU mây và đảo)
        //   layer08_nui_gan  -> order 8  (nằm SAU mây và đảo)
        //   layer50_mat_dat  -> order 50 (nằm TRƯỚC mây và đảo)
        // Thứ tự vẽ thật = Base Sorting Order + order. Mây là +10..+20, đảo là +30.
        // Lớp càng xa (số nhỏ) càng trôi chậm. Mỗi lớp phủ kín xuống đáy nên không có lỗ hổng khi parallax.
        // Dùng Regex bắt số thứ tự sau "layer" trong tên file
        var m = System.Text.RegularExpressions.Regex.Match(file, @"^layer(\d+)_");
        if (m.Success)
        {
            // Lấy số thứ tự trong tên file làm order
            int order = int.Parse(m.Groups[1].Value);
            l.order = order;
            // Parallax = 0.06 + order * 0.015 (kẹp trong 0.05..0.3); lớp order >= 50 cố định 0.30
            l.parallax = order >= 50 ? 0.30f : Mathf.Clamp(0.06f + order * 0.015f, 0.05f, 0.3f);   // 4->0.12, 8->0.18, 50->0.30
            // Lớp mặt đất (order >= 50) lắc ngang ít hơn
            l.swayPercent = order >= 50 ? 0.4f : 0.8f;
            return l;
        }

        // Tên cũ (tương thích ngược)
        // Nhận diện lớp theo từ khóa trong tên file
        if (file.Contains("mat_dat")) { l.order = 50; l.swayPercent = 0.5f; }
        else if (file.Contains("torii")) { l.order = 51; l.swayPercent = 0.5f; }
        else if (file.Contains("tuyet_dinh")) { l.order = 41; }
        return l;
    }

    /// <summary>Mỗi file ảnh có thể có nhiều sprite con; lấy sprite lớn nhất (bỏ mảnh vụn).</summary>
    private static Sprite LoadLargestSprite(string path)
    {
        // Lấy mọi asset trong file, lọc ra Sprite, sắp theo diện tích giảm dần rồi lấy cái đầu (null nếu không có)
        return AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<Sprite>()
            .OrderByDescending(s => s.rect.width * s.rect.height)
            .FirstOrDefault();
    }

    // Menu Editor: thêm BackgroundManager vào scene hiện tại.
    [MenuItem("Jumper Jam/Background/2. Thêm BackgroundManager vào scene đang mở")]
    public static void AddManagerToScene()
    {
        // Tìm mọi BackgroundTheme trong thư mục Themes, sắp theo đường dẫn rồi nạp thành mảng
        var themes = AssetDatabase.FindAssets("t:BackgroundTheme", new[] { ThemeFolder })
            .Select(g => AssetDatabase.GUIDToAssetPath(g))
            .OrderBy(p => p)
            .Select(p => AssetDatabase.LoadAssetAtPath<BackgroundTheme>(p))
            .ToArray();

        // Chưa có theme thì báo lỗi và dừng
        if (themes.Length == 0)
        {
            Debug.LogError("[BackgroundBuilder] Chua co theme. Chay menu '1. Tao Theme...' truoc.");
            return;
        }

        // Tìm BackgroundManager trong scene, chưa có thì tạo GameObject mới (có hỗ trợ Undo)
        var mgr = Object.FindFirstObjectByType<BackgroundManager>();
        if (mgr == null)
        {
            var go = new GameObject("Background");
            Undo.RegisterCreatedObjectUndo(go, "Add Background");
            mgr = go.AddComponent<BackgroundManager>();
        }

        // Dùng SerializedObject để gán mảng themes (field private) và previewClimbSpeed
        var so = new SerializedObject(mgr);
        var arr = so.FindProperty("themes");
        arr.arraySize = themes.Length;
        for (int i = 0; i < themes.Length; i++)
            arr.GetArrayElementAtIndex(i).objectReferenceValue = themes[i];
        so.FindProperty("previewClimbSpeed").floatValue = 0.8f;   // để xem thử parallax khi chưa có gameplay
        so.ApplyModifiedProperties();

        // Đánh dấu scene đã thay đổi để Unity hỏi lưu, rồi chọn object vừa gắn
        EditorSceneManager.MarkSceneDirty(mgr.gameObject.scene);
        Selection.activeObject = mgr.gameObject;
        Debug.Log($"[BackgroundBuilder] Da gan {themes.Length} theme vao BackgroundManager. Bam Play de xem (phim N = doi theme).");
    }
}
