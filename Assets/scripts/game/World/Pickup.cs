using UnityEngine;

/// <summary>Vật phẩm: xu, ngôi sao, tim, kim cương, nam châm, thuốc hồi máu.</summary>
public class Pickup : MonoBehaviour
{
    public ItemKind Kind { get; private set; }
    // Hộp va chạm của vật phẩm, dùng để kiểm tra mèo nhặt được hay chưa.
    public Bounds Box { get { return new Bounds(transform.position, size); } }

    private Vector3 size;
    private float baseY, t, phase;
    private bool attracted;

    // Hàm static tạo GameObject vật phẩm mới với sprite, gắn component Pickup; trả về vật phẩm đó.
    public static Pickup Create(Transform parent, ItemKind kind, Sprite sprite, Vector2 pos)
    {
        // Bước 1: tạo GameObject vật phẩm, đặt vị trí và gắn vào cha
        var go = new GameObject("Item_" + kind);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        // Bước 2: thêm SpriteRenderer hiển thị sprite (sortingOrder lớn nên vẽ phía trên bục)
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 5;

        // Bước 3: gắn component Pickup, lưu loại, độ cao gốc để bồng bềnh
        var p = go.AddComponent<Pickup>();
        p.Kind = kind;
        p.baseY = pos.y;
        // Pha ngẫu nhiên (0..2π) để các vật phẩm không nhấp nhô đồng bộ
        p.phase = Random.value * 6.28f;
        // Hộp va chạm bằng 85% kích thước sprite để nhặt dễ chịu hơn
        var s = sprite.bounds.size;
        p.size = new Vector3(s.x * 0.85f, s.y * 0.85f, 10f);
        return p;
    }

    // Unity gọi mỗi frame: hút về phía mèo khi có nam châm, ngược lại bồng bềnh lên xuống.
    private void Update()
    {
        // Lấy mèo (singleton); có thể null nên phải kiểm tra bên dưới
        var player = PlayerController.Instance;

        // Chỉ khi mèo còn sống, đang có nam châm và vật phẩm là xu/kim cương thì mới bị hút
        // Nam châm: hút xu và kim cương
        if (player != null && !player.IsDead && player.MagnetActive &&
            (Kind == ItemKind.Coin || Kind == ItemKind.Diamond))
        {
            // Vector từ vật phẩm tới mèo
            Vector3 to = player.transform.position - transform.position;
            // Đã bị hút từ trước hoặc vào bán kính nam châm thì bắt đầu bay về phía mèo
            if (attracted || to.magnitude < GameConfig.MagnetRadius)
            {
                attracted = true;
                // Di chuyển theo hướng đã chuẩn hóa với tốc độ 14 đơn vị/giây; return để bỏ qua bồng bềnh
                transform.position += to.normalized * 14f * Time.deltaTime;
                return;
            }
        }
        // Hết nam châm mà đang bị hút thì dừng hút và lấy độ cao hiện tại làm mốc bồng bềnh mới
        else if (attracted)
        {
            attracted = false;
            baseY = transform.position.y;
        }

        // Bồng bềnh: y dao động theo sin quanh baseY, biên độ 0.08
        t += Time.deltaTime;
        var p = transform.position;
        p.y = baseY + Mathf.Sin(t * 3f + phase) * 0.08f;
        transform.position = p;
    }

    // Gọi khi mèo nhặt vật phẩm: hủy object khỏi thế giới.
    public void Collect() { Destroy(gameObject); }
}
