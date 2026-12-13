using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// HUD trong game, dựng hoàn toàn bằng code: tim, điểm, độ cao, xu, thanh tiến độ (Qua màn) / kỷ lục (Vô cực),
/// nút Pause, thông báo nổi. Tự tạo Canvas + EventSystem nếu scene chưa có.
/// </summary>
public class GameHUD : MonoBehaviour
{
    public event Action PauseClicked;

    private Font font;
    private Text scoreText, heightText, coinText, subText, toastText, magnetText;
    private Image[] heartImgs;
    private RectTransform barFill;
    private GameObject magnetRoot;
    private float toastTimer;
    private int shownHearts = -1;

    private static readonly Color HeartOn = Color.white;
    private static readonly Color HeartOff = new Color(0f, 0f, 0f, 0.35f);

    // Tạo Canvas + HUD mới trong scene (kèm EventSystem nếu thiếu) và trả về đối tượng GameHUD.
    public static GameHUD Create(Font font, GameSprites sp, GameMode mode, int level, int target, int bestEndless)
    {
        EnsureEventSystem();

        // Bước 1: tạo GameObject chứa Canvas vẽ UI phủ lên toàn màn hình
        var go = new GameObject("GameHUD_Canvas");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        // Bước 2: CanvasScaler co giãn UI theo độ phân giải tham chiếu 1080x1920 (match 0,5 = cân bằng rộng/cao)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        // GraphicRaycaster giúp Canvas nhận thao tác bấm
        go.AddComponent<GraphicRaycaster>();

        // Bước 3: gắn GameHUD vào Canvas, dựng giao diện rồi trả về
        var hud = go.AddComponent<GameHUD>();
        hud.Build((RectTransform)go.transform, font, sp, mode, level, target, bestEndless);
        return hud;
    }

    // Nếu scene chưa có EventSystem thì tạo mới để UI nhận được thao tác bấm.
    private static void EnsureEventSystem()
    {
        // Đã có EventSystem thì không cần tạo thêm
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
// Dự án dùng Input System mới thì dùng module UI của nó, ngược lại dùng module cũ
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    // ====================== Dựng giao diện ======================
    // Dựng toàn bộ giao diện HUD bằng code: tim, xu, nam châm, điểm, độ cao, thanh tiến độ, nút Pause, thông báo.
    private void Build(RectTransform root, Font f, GameSprites sp, GameMode mode, int level, int target, int best)
    {
        font = f;
        // inset: khoảng hở phía trên (tai thỏ/thanh trạng thái) đổi từ pixel màn hình sang đơn vị canvas (cao 1920)
        float inset = Mathf.Max(0f, (Screen.height - Screen.safeArea.yMax)) * (1920f / Mathf.Max(1, Screen.height));
        // top: tọa độ Y tính từ mép trên (âm = đi xuống), cộng thêm 28 để chừa lề
        float top = -(inset + 28f);

        // --- Tim (trái trên) ---
        // Tạo mảng ảnh tim đúng số tim tối đa
        heartImgs = new Image[GameConfig.MaxHearts];
        for (int i = 0; i < heartImgs.Length; i++)
        {
            var rt = UIFactory.NewRT("Heart" + i, root);
            // Neo góc trái-trên, mỗi tim lệch sang phải 92 px theo chỉ số i
            Corner(rt, new Vector2(0, 1), new Vector2(30f + i * 92f, top), new Vector2(84, 76));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp.heart;
            img.preserveAspect = true;
            img.raycastTarget = false;
            heartImgs[i] = img;
        }

        // --- Xu (dưới tim) ---
        // Biểu tượng xu nằm dưới hàng tim
        var coinIcon = UIFactory.NewRT("CoinIcon", root);
        Corner(coinIcon, new Vector2(0, 1), new Vector2(30f, top - 92f), new Vector2(64, 64));
        var ci = coinIcon.gameObject.AddComponent<Image>();
        ci.sprite = sp.coin; ci.preserveAspect = true; ci.raycastTarget = false;

        // Chữ số xu nằm bên phải biểu tượng
        var coinRT = UIFactory.NewRT("CoinText", root);
        Corner(coinRT, new Vector2(0, 1), new Vector2(104f, top - 92f), new Vector2(260, 64));
        coinText = UIFactory.AddText(coinRT, "0", 46, FontStyle.Bold, Color.white, font, TextAnchor.MiddleLeft);
        Outline(coinText);

        // --- Nam châm (dưới xu) ---
        // magnetRoot là nhóm nam châm (icon + thời gian) để ẩn/hiện cả cụm
        magnetRoot = UIFactory.NewRT("Magnet", root).gameObject;
        var mrt = (RectTransform)magnetRoot.transform;
        Corner(mrt, new Vector2(0, 1), new Vector2(30f, top - 166f), new Vector2(330, 64));
        // Icon nam châm: bám cạnh trái, cao bằng nhóm cha, rộng 64
        var mi = UIFactory.NewRT("Icon", mrt);
        mi.anchorMin = new Vector2(0, 0); mi.anchorMax = new Vector2(0, 1);
        mi.pivot = new Vector2(0, 0.5f); mi.sizeDelta = new Vector2(64, 0); mi.anchoredPosition = Vector2.zero;
        var mimg = mi.gameObject.AddComponent<Image>();
        mimg.sprite = sp.magnet; mimg.preserveAspect = true; mimg.raycastTarget = false;
        // Chữ thời gian còn lại nằm bên phải icon (chừa 74 px bên trái)
        var mt = UIFactory.NewRT("Time", mrt);
        UIFactory.Stretch(mt, new Vector2(74, 0), Vector2.zero);
        magnetText = UIFactory.AddText(mt, "", 42, FontStyle.Bold, UIFactory.Gold, font, TextAnchor.MiddleLeft);
        Outline(magnetText);
        // Ban đầu ẩn nhóm nam châm, chỉ hiện khi đang có hiệu lực (xem Refresh)
        magnetRoot.SetActive(false);

        // --- Nút Pause (phải trên) ---
        var pauseRT = UIFactory.NewRT("PauseButton", root);
        Corner(pauseRT, new Vector2(1, 1), new Vector2(-30f, top), new Vector2(110, 112));
        var pimg = pauseRT.gameObject.AddComponent<Image>();
        pimg.sprite = sp.pause_button;
        pimg.preserveAspect = true;
        // Gắn Button lên ảnh để bấm được
        var pbtn = pauseRT.gameObject.AddComponent<Button>();
        pbtn.targetGraphic = pimg;
        // Khi bấm: phát âm click rồi báo sự kiện PauseClicked (kiểm tra null vì có thể chưa ai đăng ký)
        pbtn.onClick.AddListener(() => { UIFactory.Sfx("click"); if (PauseClicked != null) PauseClicked(); });
        // Nếu không có sprite nút Pause thì tô nền cam và vẽ chữ "II" thay thế
        if (sp.pause_button == null) { pimg.color = UIFactory.Orange; UIFactory.AddText(pauseRT, "II", 56, FontStyle.Bold, Color.white, font); }

        // --- Điểm + độ cao (giữa trên) ---
        var sRT = UIFactory.NewRT("Score", root);
        Corner(sRT, new Vector2(0.5f, 1), new Vector2(0, top), new Vector2(480, 84));
        scoreText = UIFactory.AddText(sRT, "0", 72, FontStyle.Bold, Color.white, font);
        Outline(scoreText);

        var hRT = UIFactory.NewRT("Height", root);
        Corner(hRT, new Vector2(0.5f, 1), new Vector2(0, top - 84f), new Vector2(480, 54));
        heightText = UIFactory.AddText(hRT, "0 m", 44, FontStyle.Bold, UIFactory.Gold, font);
        Outline(heightText);

        // --- Tiến độ (Qua màn) / Kỷ lục (Vô cực) ---
        if (mode == GameMode.Level)
        {
            // Nền thanh tiến độ (đen mờ)
            var bg = UIFactory.NewRT("BarBg", root);
            Corner(bg, new Vector2(0.5f, 1), new Vector2(0, top - 150f), new Vector2(640, 26));
            UIFactory.AddImage(bg, new Color(0f, 0f, 0f, 0.4f));
            // Phần lấp đầy: neo bên trái, độ rộng đổi theo anchorMax.x (cập nhật trong Refresh)
            var fill = UIFactory.NewRT("BarFill", bg);
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = Vector2.zero; fill.offsetMax = Vector2.zero;
            UIFactory.AddImage(fill, UIFactory.Green);
            barFill = fill;

            // Nhãn hiển thị số màn và độ cao đích
            var lRT = UIFactory.NewRT("LevelLabel", root);
            Corner(lRT, new Vector2(0.5f, 1), new Vector2(0, top - 182f), new Vector2(640, 48));
            subText = UIFactory.AddText(lRT, "MÀN " + level + "  •  ĐÍCH " + target + " m", 34, FontStyle.Bold, Color.white, font);
            Outline(subText);
        }
        else
        {
            // Chế độ Vô cực: chỉ hiện nhãn kỷ lục
            var lRT = UIFactory.NewRT("BestLabel", root);
            Corner(lRT, new Vector2(0.5f, 1), new Vector2(0, top - 144f), new Vector2(640, 48));
            subText = UIFactory.AddText(lRT, "Kỷ lục: " + best, 34, FontStyle.Bold, Color.white, font);
            Outline(subText);
        }

        // --- Thông báo nổi ---
        var tRT = UIFactory.NewRT("Toast", root);
        // Toast neo ở 66% chiều cao màn hình, chính giữa chiều ngang
        tRT.anchorMin = tRT.anchorMax = new Vector2(0.5f, 0.66f);
        tRT.pivot = new Vector2(0.5f, 0.5f);
        tRT.sizeDelta = new Vector2(960, 120);
        tRT.anchoredPosition = Vector2.zero;
        toastText = UIFactory.AddText(tRT, "", 60, FontStyle.Bold, UIFactory.Gold, font);
        Outline(toastText);
        // Ban đầu trong suốt (alpha = 0) nên không nhìn thấy
        toastText.color = new Color(1f, 1f, 1f, 0f);
    }

    // ====================== Cập nhật ======================
    // Cập nhật HUD mỗi frame: điểm, độ cao, xu, tim, thanh tiến độ, nam châm và hiệu ứng mờ dần của thông báo.
    public void Refresh(int score, int heightM, int coins, int hearts, float progress01, float magnetRemain)
    {
        // Cập nhật chữ điểm, độ cao, số xu
        scoreText.text = score.ToString();
        heightText.text = heightM + " m";
        coinText.text = coins.ToString();

        // Chỉ vẽ lại tim khi số tim đổi (shownHearts lưu số tim đã hiển thị)
        if (hearts != shownHearts)
        {
            shownHearts = hearts;
            for (int i = 0; i < heartImgs.Length; i++)
                // Tim thứ i sáng nếu i < số tim còn lại, ngược lại làm mờ
                heartImgs[i].color = i < hearts ? HeartOn : HeartOff;
        }

        // Thanh tiến độ chỉ có ở chế độ Qua màn; kéo giãn bằng anchorMax.x giới hạn trong [0,1]
        if (barFill != null)
            barFill.anchorMax = new Vector2(Mathf.Clamp01(progress01), 1f);

        // Nam châm đang hoạt động khi thời gian còn lại > 0
        bool magnet = magnetRemain > 0f;
        // Chỉ gọi SetActive khi trạng thái thật sự đổi để tránh làm thừa
        if (magnetRoot.activeSelf != magnet) magnetRoot.SetActive(magnet);
        // Làm tròn lên để hiện số giây còn lại
        if (magnet) magnetText.text = Mathf.CeilToInt(magnetRemain) + "s";

        // Hiệu ứng thông báo: đếm ngược thời gian, mờ dần ở 0,5 giây cuối và trôi dần lên
        if (toastTimer > 0f)
        {
            // Dùng unscaledDeltaTime để vẫn chạy khi game đang pause (timeScale = 0)
            toastTimer -= Time.unscaledDeltaTime;
            // a giảm từ 1 về 0 trong 0,5 giây cuối
            float a = Mathf.Clamp01(toastTimer / 0.5f);
            // Color là struct nên phải copy ra c, sửa alpha rồi gán lại; a*2 làm chữ mờ nhanh hơn
            var c = toastText.color; c.a = Mathf.Min(1f, a * 2f); toastText.color = c;
            // Trôi lên 0 đến 60 px theo thời gian đã qua trong 1,2 giây
            toastText.rectTransform.anchoredPosition = new Vector2(0f, (1f - Mathf.Clamp01(toastTimer / 1.2f)) * 60f);
        }
    }

    // Hiện thông báo nổi ngắn trên màn hình trong khoảng 1,2 giây.
    public void Toast(string msg)
    {
        // Đặt nội dung và bắt đầu đếm 1,2 giây
        toastText.text = msg;
        toastTimer = 1.2f;
        // Đặt alpha = 1 để chữ hiện rõ ngay
        var c = toastText.color; c.a = 1f; toastText.color = c;
    }

    // ====================== Hỗ trợ ======================
    // Đặt RectTransform neo vào một góc với vị trí và kích thước cho trước.
    private static void Corner(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        // anchorMin = anchorMax = anchor: phần tử giữ kích thước cố định, bám vào điểm neo
        rt.anchorMin = rt.anchorMax = anchor;
        // Pivot trùng điểm neo để vị trí pos tính từ chính góc đó
        rt.pivot = anchor;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    // Thêm viền/bóng đen cho chữ để dễ đọc trên mọi nền.
    private static void Outline(Text t)
    {
        // Thêm component Outline để vẽ viền/bóng quanh chữ
        var o = t.gameObject.AddComponent<Outline>();
        o.effectColor = new Color32(70, 42, 16, 255);
        o.effectDistance = new Vector2(3f, -3f);
    }
}
