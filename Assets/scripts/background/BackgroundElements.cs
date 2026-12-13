using UnityEngine;

// =====================================================================
//  Các "phần tử nền" (không phải MonoBehaviour). BackgroundManager gọi Tick() mỗi frame.
//  Mỗi loại phần tử có kiểu chuyển động riêng (Strategy / Polymorphism):
//    FrameLayerElement : trời, núi, mặt đất  -> trôi chậm theo độ cao + lắc ngang rất nhẹ
//    CelestialElement  : mặt trăng           -> nhấp nhô + phập phồng nhẹ
//    FloatingElement   : mây, đảo nổi        -> mây trôi ngang, đảo lơ lửng lên xuống
// =====================================================================

/// <summary>Kích thước khung nhìn (đơn vị world) và tỉ lệ phóng ảnh nền.</summary>
public struct BgView
{
    public float Width, Height, Scale;
    public Vector2 FramePx;     // kích thước khung ảnh gốc (pixel), lấy từ sprite trời
}

public abstract class BgElement
{
    protected Transform holder;                 // nằm ở TÂM sprite -> xoay/phóng/lật quanh tâm, không phụ thuộc pivot
    protected SpriteRenderer[] renderers;

    public float Width { get; private set; }    // kích thước sau khi phóng (đơn vị world)
    public float Height { get; private set; }

    /// <param name="flipX">Lật ngang cả phần tử (tạo sự đa dạng khi dùng lại cùng 1 sprite)</param>
    /// <param name="cut">Sprite chỉ có nửa: ghép thêm bản lật đối xứng ở phía mép cắt</param>
    protected void Create(Transform parent, string objName, Sprite sprite, int order, float scale,
                          bool flipX = false, HalfCut cut = HalfCut.None)
    {
        // Tạo object holder làm gốc để xoay/phóng/lật quanh tâm sprite
        holder = new GameObject(objName).transform;
        holder.SetParent(parent, false);
        // Lật ngang bằng cách đặt scale.x âm
        holder.localScale = new Vector3(flipX ? -scale : scale, scale, scale);

        // Kích thước sprite theo đơn vị world (pixel / pixelsPerUnit)
        float ppu = sprite.pixelsPerUnit;
        float w = sprite.rect.width / ppu;
        float h = sprite.rect.height / ppu;

        // Sprite vẽ theo pivot -> dịch ngược lại để TÂM sprite trùng gốc của holder
        Vector2 cfp = (sprite.rect.size * 0.5f - sprite.pivot) / ppu;   // center - pivot

        // Trường hợp sprite đầy đủ: chỉ cần một renderer
        if (cut == HalfCut.None)
        {
            renderers = new[] { MakeRenderer(holder, "Sprite", sprite, order, new Vector3(-cfp.x, -cfp.y, 0f), false) };
            Width = w * scale;
        }
        else
        {
            // Bản gốc nằm ở một nửa, bản lật đối xứng nằm nửa còn lại; hai mép phẳng chạm nhau ở giữa
            float shift = (cut == HalfCut.Left) ? w * 0.5f : -w * 0.5f;
            var orig = MakeRenderer(holder, "Sprite", sprite, order, new Vector3(-cfp.x + shift, -cfp.y, 0f), false);
            var mirror = MakeRenderer(holder, "SpriteMirror", sprite, order, new Vector3(cfp.x - shift, -cfp.y, 0f), true);
            renderers = new[] { orig, mirror };
            Width = w * 2f * scale;
        }
        Height = h * scale;
    }

    // Tạo một SpriteRenderer con với sprite, thứ tự vẽ, vị trí (có thể lật); trả về renderer đó.
    private static SpriteRenderer MakeRenderer(Transform parent, string name, Sprite sprite, int order,
                                               Vector3 localPos, bool flipX)
    {
        // Tạo GameObject con gắn SpriteRenderer rồi cấu hình sprite, thứ tự vẽ, lật ngang
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sortingOrder = order;
        r.flipX = flipX;
        return r;
    }

    // Đặt vị trí tâm của phần tử trong không gian world.
    protected void SetCenter(float x, float y)
    {
        holder.localPosition = new Vector3(x, y, 0f);
    }

    // Đặt độ trong suốt (alpha) cho tất cả sprite của phần tử.
    public void SetAlpha(float a)
    {
        foreach (var r in renderers)
        {
            // Color là struct nên phải lấy ra, sửa alpha rồi gán lại
            var c = r.color;
            c.a = a;
            r.color = c;
        }
    }

    // Hủy GameObject của phần tử khỏi scene.
    public void Destroy()
    {
        if (holder != null) Object.Destroy(holder.gameObject);
    }

    // Cập nhật phần tử mỗi frame (time: thời gian, dt: delta time, climb: độ cao đã leo); lớp con tự cài đặt.
    public abstract void Tick(float time, float dt, float climb);
}

// ---------------------------------------------------------------------
/// <summary>Trời / núi / mặt đất: ảnh nằm đúng vị trí gốc trong khung 396x1240.</summary>
public class FrameLayerElement : BgElement
{
    private readonly Vector2 baseCenter;
    private readonly float parallax, maxOffset, swayAmp, swayOmega, phase;

    // Constructor: tạo lớp nền theo khung hình với sprite, thứ tự vẽ và thông số view.
    public FrameLayerElement(Transform parent, string name, Sprite sprite, int order, BgView view,
                             Vector2 frameCenter, float parallax, float maxOffset,
                             float swayAmp, float swayPeriod)
    {
        Create(parent, name, sprite, order, view.Scale);

        // Sprite đã bị cắt gọn trong ảnh gốc -> dùng rect để tìm lại đúng vị trí trong khung
        Vector2 offsetPx = sprite.rect.center - view.FramePx * 0.5f;
        // Tâm gốc = tâm khung + độ lệch của sprite trong khung (đổi pixel sang world)
        baseCenter = frameCenter + offsetPx / sprite.pixelsPerUnit * view.Scale;

        this.parallax = parallax;
        this.maxOffset = maxOffset;
        this.swayAmp = swayAmp;
        // Đổi chu kỳ (giây) thành tốc độ góc omega = 2π / chu kỳ; chu kỳ gần 0 thì tắt lắc
        swayOmega = swayPeriod > 0.01f ? Mathf.PI * 2f / swayPeriod : 0f;
        // Pha ngẫu nhiên để các phần tử không dao động đồng bộ với nhau
        phase = Random.value * Mathf.PI * 2f;
    }

    // Cập nhật vị trí lớp nền: trôi xuống theo parallax khi leo và lắc ngang nhẹ.
    public override void Tick(float time, float dt, float climb)
    {
        // Độ trôi xuống = độ leo * hệ số parallax, giới hạn tối đa maxOffset
        float off = Mathf.Min(climb * parallax, maxOffset);
        // Lắc ngang theo sin: biên độ * sin(thời gian * omega + pha); không có lắc thì bằng 0
        float sx = swayAmp > 0f ? Mathf.Sin(time * swayOmega + phase) * swayAmp : 0f;
        // Đặt vị trí: lệch ngang sx, trôi xuống off
        SetCenter(baseCenter.x + sx, baseCenter.y - off);
    }
}

// ---------------------------------------------------------------------
/// <summary>Mặt trăng / mặt trời: ghim theo vị trí màn hình, nhấp nhô + phập phồng rất nhẹ.</summary>
public class CelestialElement : BgElement
{
    private readonly Vector2 basePos;
    private readonly float parallax, maxOffset, baseScale, bobAmp, bobOmega, phase;

    // Constructor: tạo vật thể trên trời (mặt trăng/mặt trời) với sprite và tỉ lệ.
    public CelestialElement(Transform parent, string name, Sprite sprite, int order, float scale,
                            Vector2 screenPos, float screenHeight, float motion)
    {
        Create(parent, name, sprite, order, scale);
        basePos = screenPos;
        baseScale = scale;
        // parallax rất nhỏ nên mặt trăng gần như đứng yên khi leo
        parallax = 0.03f;
        // Giới hạn độ trôi xuống tối đa 25% chiều cao màn hình
        maxOffset = screenHeight * 0.25f;
        // Biên độ nhấp nhô = 0.6% chiều cao màn hình * độ mạnh chuyển động
        bobAmp = screenHeight * 0.006f * motion;
        // Chu kỳ nhấp nhô 7 giây (omega = 2π / 7)
        bobOmega = Mathf.PI * 2f / 7f;
        phase = Random.value * Mathf.PI * 2f;
    }

    // Cập nhật vật thể trên trời: trôi xuống theo parallax, nhấp nhô và phóng nhẹ.
    public override void Tick(float time, float dt, float climb)
    {
        float off = Mathf.Min(climb * parallax, maxOffset);
        // s = sin(...) nằm trong [-1, 1], dùng chung cho nhấp nhô và phập phồng
        float s = Mathf.Sin(time * bobOmega + phase);
        // Vị trí: trôi xuống theo parallax, cộng nhấp nhô lên xuống theo s
        SetCenter(basePos.x, basePos.y - off + s * bobAmp);
        // Phóng/thu nhỏ ±1.5% theo s để tạo hiệu ứng phập phồng
        holder.localScale = Vector3.one * (baseScale * (1f + 0.015f * s));
    }
}

// ---------------------------------------------------------------------
public struct FloatParams
{
    public float parallax;     // tốc độ trôi xuống khi leo cao
    public float drift;        // trôi ngang (đơn vị world / giây), mây dùng
    public float bobAmp;       // biên độ lên xuống
    public float bobPeriod;
    public float swayAmp;      // biên độ lắc ngang
    public float swayPeriod;
    public float rotDeg;       // góc nghiêng nhẹ (độ)
}

/// <summary>
/// Mây và đảo nổi: trôi/lơ lửng nhẹ nhàng, khi trôi ra khỏi đáy màn hình thì tái sử dụng
/// ở phía trên (vị trí ngang ngẫu nhiên) -> nền vô tận khi leo cao ở chế độ Vô cực.
/// </summary>
public class FloatingElement : BgElement
{
    private readonly BgView view;
    private readonly FloatParams p;
    private readonly float baseY, omegaB, omegaS, phaseB, phaseS;
    private float x;
    private int lastCycle = int.MinValue;

    // Constructor: tạo phần tử trôi nổi (mây/đảo) với sprite, tỉ lệ, lật và kiểu cắt.
    public FloatingElement(Transform parent, string name, Sprite sprite, int order, float scale,
                           BgView view, FloatParams p, float x0, float y0,
                           bool flipX = false, HalfCut cut = HalfCut.None)
    {
        Create(parent, name, sprite, order, scale, flipX, cut);
        this.view = view;
        this.p = p;
        x = x0;
        baseY = y0;
        // Đổi chu kỳ thành tốc độ góc omega cho nhấp nhô (B) và lắc ngang (S); chu kỳ gần 0 thì tắt
        omegaB = p.bobPeriod > 0.01f ? Mathf.PI * 2f / p.bobPeriod : 0f;
        omegaS = p.swayPeriod > 0.01f ? Mathf.PI * 2f / p.swayPeriod : 0f;
        // Pha ngẫu nhiên để các phần tử không dao động đồng bộ
        phaseB = Random.value * Mathf.PI * 2f;
        phaseS = Random.value * Mathf.PI * 2f;
    }

    // Cập nhật phần tử trôi: trôi ngang, cuộn dọc vô tận, nhấp nhô, lắc và xoay nhẹ.
    public override void Tick(float time, float dt, float climb)
    {
        // Trôi ngang (mây) và quay vòng khi ra khỏi mép màn hình
        if (p.drift != 0f)
        {
            // Dịch ngang theo drift * dt (dt giúp tốc độ không phụ thuộc framerate)
            x += p.drift * dt;
            // lim = nửa bề rộng màn hình + nửa bề rộng phần tử (tức đã ra hẳn khỏi màn hình)
            float lim = view.Width * 0.5f + Width * 0.5f;
            // Ra khỏi mép này thì xuất hiện lại ở mép đối diện
            if (x > lim) x = -lim;
            else if (x < -lim) x = lim;
        }

        // Trôi xuống theo độ cao + quay vòng theo chiều dọc
        // v = vị trí dọc "ảo", giảm dần khi leo cao theo parallax
        float v = baseY - climb * p.parallax;
        // span = chiều cao màn hình + chiều cao phần tử: quãng đường của một vòng cuộn
        float span = view.Height + Height;
        float half = span * 0.5f;
        // t = v chuẩn hóa theo vòng (phần nguyên = số vòng đã qua)
        float t = (v + half) / span;
        // cycle = số vòng hiện tại (làm tròn xuống)
        int cycle = Mathf.FloorToInt(t);
        // Khi sang vòng mới (không phải lần đầu) thì đổi vị trí ngang ngẫu nhiên
        if (lastCycle != int.MinValue && cycle != lastCycle)
            x = Random.Range(-0.45f, 0.45f) * view.Width;   // xuất hiện lại ở chỗ khác
        // Lưu lại số vòng hiện tại để so sánh ở frame sau
        lastCycle = cycle;
        // y = phần lẻ của t * span - half: đưa về khoảng [-half, half] nên cuộn vô tận
        float y = (t - cycle) * span - half;

        // Nhấp nhô lên xuống và lắc ngang theo sin; biên độ bằng 0 thì không dao động
        float bob = p.bobAmp > 0f ? Mathf.Sin(time * omegaB + phaseB) * p.bobAmp : 0f;
        float sway = p.swayAmp > 0f ? Mathf.Sin(time * omegaS + phaseS) * p.swayAmp : 0f;
        SetCenter(x + sway, y + bob);

        // Nghiêng nhẹ quanh trục Z theo sin: Quaternion.Euler(0, 0, góc)
        if (p.rotDeg > 0f)
            holder.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * omegaS + phaseS) * p.rotDeg);
    }
}