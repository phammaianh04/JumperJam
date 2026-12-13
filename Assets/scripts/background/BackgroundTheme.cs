using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Sprite bị cắt đôi: mép phẳng nằm ở bên nào (lật đối xứng ghép lại thành sprite đầy đủ).</summary>
public enum HalfCut { None, Left, Right }

/// <summary>
/// Dữ liệu của 1 bộ nền (vd: bg1_ngay_dao_xanh): trời, núi, mây, đảo nổi, mặt trăng...
/// Tạo tự động bằng menu:  Jumper Jam > Background > 1. Tạo Theme từ thư mục 08_background
/// </summary>
[CreateAssetMenu(fileName = "BackgroundTheme", menuName = "Jumper Jam/Background Theme")]
public class BackgroundTheme : ScriptableObject
{
    /// <summary>Sprite chỉ có một nửa (mép cắt phẳng). Khi chạy sẽ tự ghép thêm bản lật đối xứng.</summary>
    [Serializable]
    public class HalfSprite
    {
        public Sprite sprite;
        public HalfCut cut = HalfCut.Left;
    }

    [Serializable]
    public class FrameLayer
    {
        public string name;
        public Sprite sprite;
        [Tooltip("Tốc độ trôi xuống khi leo cao (0 = đứng yên trên màn hình, 1 = trôi như vật thể trong game)")]
        [Range(0f, 1f)] public float parallax = 0.25f;
        [Tooltip("Thứ tự vẽ (cộng với Base Sorting Order của BackgroundManager)")]
        public int order = 40;
        [Tooltip("Biên độ lắc ngang rất nhẹ (% chiều rộng màn hình). 0 = không lắc")]
        public float swayPercent = 0.8f;
        public float swayPeriod = 9f;
    }

    public string themeName;

    [Header("Trời (ảnh nền toàn khung)")]
    public Sprite sky;
    [Tooltip("Trời trượt xuống chậm khi leo cao để lộ phần trên của ảnh")]
    [Range(0f, 0.3f)] public float skyParallax = 0.08f;

    [Header("Núi / mặt đất / cổng torii... (đặt đúng vị trí gốc trong khung ảnh)")]
    public List<FrameLayer> layers = new List<FrameLayer>();

    [Header("Mặt trăng / mặt trời (tùy chọn)")]
    public Sprite celestial;
    [Tooltip("Vị trí trên màn hình (0..1). (0,0) = góc dưới trái")]
    public Vector2 celestialAnchor = new Vector2(0.72f, 0.82f);
    [Range(0.2f, 1.5f)] public float celestialScale = 1f;

    [Header("Mây")]
    [Tooltip("Mây nguyên vẹn")]
    public List<Sprite> clouds = new List<Sprite>();
    [Tooltip("Mây chỉ có một nửa (mép cắt phẳng) -> tự lật đối xứng ghép thành mây đầy đủ")]
    public List<HalfSprite> halfClouds = new List<HalfSprite>();
    [Min(0)] public int cloudCount = 7;
    [Tooltip("Cỡ mây so với cỡ gốc (nhỏ = ở xa)")]
    public Vector2 cloudScale = new Vector2(0.5f, 0.85f);
    [Tooltip("Tốc độ trôi ngang (% chiều rộng màn hình mỗi giây): xa -> gần")]
    public Vector2 cloudDrift = new Vector2(0.8f, 2.5f);
    public bool cloudsMoveRight = true;
    [Range(0.1f, 0.8f)] public float cloudMaxWidth = 0.55f;

    [Header("Đảo nổi")]
    public List<Sprite> islands = new List<Sprite>();
    [Min(0)] public int islandCount = 4;
    public Vector2 islandScale = new Vector2(0.6f, 0.85f);
    [Tooltip("Giới hạn chiều cao đảo so với chiều cao màn hình (tránh đảo quá to)")]
    [Range(0.1f, 0.8f)] public float islandMaxHeight = 0.3f;
    [Range(0.1f, 0.8f)] public float islandMaxWidth = 0.5f;

    [Header("Độ mạnh chuyển động nhẹ (1 = mặc định, 0 = đứng yên)")]
    [Range(0f, 3f)] public float motionStrength = 1f;
}