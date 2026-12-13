using UnityEngine;
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
#endif

/// <summary>
/// Giữ tham chiếu tới toàn bộ sprite dùng trong GameScene (game dựng đối tượng bằng code nên cần danh sách này).
/// Tên field = tên sprite (bỏ đuôi _0). Bấm chuột phải component > "Tự động gắn hình" để gắn tự động.
/// </summary>
public class GameSprites : MonoBehaviour
{
    public static GameSprites Instance { get; private set; }

    [Header("Nhân vật")]
    public Sprite idle;
    public Sprite run, jump, fall, hurt_die;

    [Header("Bục")]
    public Sprite grass_flower_1;
    public Sprite grass_flower_2, grass_flower_3, grass_short_1, grass_wide_1, grass_wide_2, grass_small, grass_sandy;
    public Sprite ice, moving, spring, wood;

    [Header("Kẻ thù")]
    public Sprite bird;
    public Sprite ghost, robot, spike, storm_cloud;

    [Header("Vật phẩm")]
    public Sprite coin;
    public Sprite diamond, heart, magnet, potion, star;

    [Header("UI")]
    public Sprite pause_button;

    // Unity tự gọi 1 lần khi object được tạo: gán Instance để truy cập từ nơi khác.
    private void Awake() { Instance = this; }
    // Unity tự gọi khi object bị hủy: bỏ Instance nếu đang trỏ tới object này.
    private void OnDestroy() { if (Instance == this) Instance = null; }

    // ====================== Truy xuất ======================
    private static Sprite PickNonNull(System.Random rng, params Sprite[] list) //Chọn ngẫu nhiên 1 ảnh hợp lệ (không bị trống)
    {
        // params Sprite[] cho phép truyền số ảnh bất kỳ; n = số ảnh hợp lệ (khác null)
        int n = 0;
        foreach (var s in list) if (s != null) n++;
        // Không có ảnh hợp lệ nào thì trả về null
        if (n == 0) return null;
        // Chọn ngẫu nhiên thứ tự k trong khoảng 0..n-1
        int k = rng.Next(n);
        // Duyệt lại danh sách, bỏ qua ảnh null và đếm lùi k để tìm ảnh được chọn
        foreach (var s in list)
        {
            if (s == null) continue;
            // k-- == 0: so sánh k với 0 rồi mới giảm k; về 0 nghĩa là ảnh này được chọn
            if (k-- == 0) return s;
        }
        return null;
    }
    
    //Gọi hàm PickNonNull ở trên để bốc ngẫu nhiên 1 trong 8 mẫu bục cỏ
    public Sprite GrassSprite(System.Random rng) 
    {
        return PickNonNull(rng, grass_flower_1, grass_flower_2, grass_flower_3, grass_short_1,
                           grass_wide_1, grass_wide_2, grass_small, grass_sandy);
    }
    
    //Tương tự nhưng chỉ bốc trong 3 mẫu bục cỏ bản rộng
    public Sprite WideGrassSprite(System.Random rng)
    {
        return PickNonNull(rng, grass_wide_1, grass_wide_2, grass_flower_1);
    }

    //tra cứu ảnh theo loại
    public Sprite PlatformSprite(PlatformKind k, System.Random rng)
    {
        // Chọn ảnh theo loại bục; bục cỏ (mặc định) bốc ngẫu nhiên một mẫu
        switch (k)
        {
            case PlatformKind.Spring: return spring;
            case PlatformKind.Wood: return wood;
            case PlatformKind.Ice: return ice;
            case PlatformKind.Moving: return moving;
            default: return GrassSprite(rng);
        }
    }

    // Trả về sprite tương ứng với loại kẻ thù k.
    public Sprite EnemySprite(EnemyKind k)
    {
        // Mỗi loại kẻ thù ứng với một sprite; loại còn lại (mặc định) là mây sấm
        switch (k)
        {
            case EnemyKind.Bird: return bird;
            case EnemyKind.Spike: return spike;
            case EnemyKind.Ghost: return ghost;
            case EnemyKind.Robot: return robot;
            default: return storm_cloud;
        }
    }

    // Trả về sprite tương ứng với loại vật phẩm k.
    public Sprite ItemSprite(ItemKind k)
    {
        // Mỗi loại vật phẩm ứng với một sprite; loại còn lại (mặc định) là bình thuốc
        switch (k)
        {
            case ItemKind.Coin: return coin;
            case ItemKind.Star: return star;
            case ItemKind.Heart: return heart;
            case ItemKind.Diamond: return diamond;
            case ItemKind.Magnet: return magnet;
            default: return potion;
        }
    }

    // ====================== Chỉ trong Editor ======================
#if UNITY_EDITOR
    // Unity gọi trong Editor khi thêm component hoặc bấm Reset: tự động gắn hình.
    private void Reset() { AutoAssign(); }

    // Menu chuột phải trong Inspector: tự tìm và gắn sprite vào các field theo tên (chỉ chạy trong Editor).
    [ContextMenu("Tự động gắn hình (theo tên field)")]
    public void AutoAssign()
    {
        // Danh sách thư mục chứa ảnh cần quét
        var folders = new[]
        {
            "Assets/01_nhan_vat", "Assets/02_platform", "Assets/03_ke_thu",
            "Assets/04_vat_pham", "Assets/05_ui", "Assets/06_hieu_ung"
        };

        // Bước 1: dựng bảng tra từ tên sprite sang sprite
        var map = new Dictionary<string, Sprite>();
        // FindAssets trả về GUID của mọi Texture2D nằm trong các thư mục trên
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", folders))
        {
            // Đổi GUID thành đường dẫn file ảnh
            string path = AssetDatabase.GUIDToAssetPath(guid);
            // Một file ảnh có thể chứa nhiều sprite (cắt lát), nên lấy tất cả
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                // Pattern matching: nếu o là Sprite thì gán vào biến sp
                if (o is Sprite sp)
                {
                    string n = sp.name;
                    if (n.EndsWith("_0")) n = n.Substring(0, n.Length - 2);   // idle_0 -> idle
                    // Nếu trùng tên thì chỉ giữ sprite đầu tiên
                    if (!map.ContainsKey(n)) map[n] = sp;
                }
            }
        }

        // Bước 2: duyệt các field public của GameSprites bằng reflection; ok/miss đếm số field gắn được/thiếu
        int ok = 0, miss = 0;
        foreach (var f in typeof(GameSprites).GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            // Bỏ qua field không phải kiểu Sprite
            if (f.FieldType != typeof(Sprite)) continue;
            // Có sprite cùng tên field thì gán bằng reflection (SetValue), không có thì cảnh báo
            if (map.TryGetValue(f.Name, out var s)) { f.SetValue(this, s); ok++; }
            else { miss++; Debug.LogWarning("[GameSprites] Khong tim thay sprite '" + f.Name + "'"); }
        }
        // Báo Unity biết object đã thay đổi để dữ liệu được lưu vào scene
        EditorUtility.SetDirty(this);
        Debug.Log("[GameSprites] Da gan " + ok + " hinh, thieu " + miss + " hinh.");
    }
#endif
}
