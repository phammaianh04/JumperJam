using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
// #if UNITY_EDITOR: các dòng using/code trong khối này chỉ được biên dịch trong Unity Editor, không có trong bản build.
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// AudioManager cho Jumper Jam.
/// Cách dùng:
///   AudioManager.Instance.PlaySFX("coin");
///   AudioManager.Instance.PlayMusic("bgm_gameplay_day");
///   AudioManager.Instance.StopMusic();
/// Hoặc gọi tĩnh cho ngắn: AudioManager.Play("jump");
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Serializable]
    public class Sound
    {
        public string name;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
    }

    [Header("Thư mục âm thanh (dùng cho nút tự động điền)")]
    [SerializeField] private string sfxFolder = "Assets/09_audio/sfx";
    [SerializeField] private string musicFolder = "Assets/09_audio/music";

    [Header("Danh sách âm thanh")]
    public List<Sound> sfx = new List<Sound>();
    public List<Sound> music = new List<Sound>();

    [Header("Cài đặt")]
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.45f;
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;
    [SerializeField] private int sfxChannels = 8;           // số tiếng SFX phát cùng lúc
    [SerializeField] private float musicFadeTime = 0.6f;    // thời gian chuyển nhạc (giây)

    private const string KeyMusicVol = "audio_music_vol";
    private const string KeySfxVol = "audio_sfx_vol";
    private const string KeyMuted = "audio_muted";
    private const string KeyMusicMuted = "audio_music_muted";

    private Dictionary<string, Sound> sfxMap;
    private Dictionary<string, Sound> musicMap;
    private AudioSource[] sfxSources;
    private AudioSource musicSource;
    private int nextSfx;
    private string currentMusic;
    private Coroutine musicRoutine;
    private bool muted;       // tắt TOÀN BỘ âm thanh
    private bool musicMuted;  // chỉ tắt NHẠC NỀN (hiệu ứng vẫn phát)

    public float MusicVolume => musicVolume;
    public float SfxVolume => sfxVolume;
    public bool Muted => muted;
    public bool MusicMuted => musicMuted;

    // ---------- Khởi tạo ----------
    // Unity tự gọi khi object được tạo: thiết lập singleton, đọc trạng thái tắt tiếng, tạo AudioSource.
    private void Awake()
    {
        // Nếu đã có AudioManager khác thì hủy bản thừa rồi thoát (singleton).
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        // Gán bản này làm instance duy nhất.
        Instance = this;
        // Giữ object không bị hủy khi đổi scene.
        DontDestroyOnLoad(gameObject);

        // musicVolume = PlayerPrefs.GetFloat(KeyMusicVol, musicVolume);
        // sfxVolume = PlayerPrefs.GetFloat(KeySfxVol, sfxVolume);
        // Đọc trạng thái tắt tiếng đã lưu trong PlayerPrefs: 1 = đang tắt, mặc định 0 = bật.
        muted = PlayerPrefs.GetInt(KeyMuted, 0) == 1;
        musicMuted = PlayerPrefs.GetInt(KeyMusicMuted, 0) == 1;

        // Dựng từ điển tra âm thanh rồi tạo các AudioSource.
        BuildMaps();
        CreateSources();
        // ApplyVolumes();
        // Lấy âm lượng từ dữ liệu save.
        SyncFromSave();
        // Đăng ký (+=) để khi cài đặt đổi thì SyncFromSave tự chạy; OnDestroy sẽ hủy đăng ký (-=).
        SaveManager.SettingsChanged += SyncFromSave;
    }

    // Tạo từ điển tra cứu nhanh âm thanh theo tên từ 2 danh sách sfx và music.
    private void BuildMaps()
    {
        sfxMap = new Dictionary<string, Sound>();
        musicMap = new Dictionary<string, Sound>();
        // Duyệt từng âm thanh; chỉ nhận cái có clip và có tên, rồi lưu vào từ điển theo tên.
        foreach (var s in sfx) if (s.clip != null && !string.IsNullOrEmpty(s.name)) sfxMap[s.name] = s;
        foreach (var m in music) if (m.clip != null && !string.IsNullOrEmpty(m.name)) musicMap[m.name] = m;
    }

    // Tạo 1 AudioSource cho nhạc nền và nhiều AudioSource cho hiệu ứng.
    private void CreateSources()
    {
        // Nhạc nền dùng 1 AudioSource riêng, bật lặp lại.
        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.loop = true;
        musicSource.playOnAwake = false;

        // Tạo mảng AudioSource cho SFX (ít nhất 1) để phát được nhiều tiếng cùng lúc.
        sfxSources = new AudioSource[Mathf.Max(1, sfxChannels)];
        for (int i = 0; i < sfxSources.Length; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            sfxSources[i] = src;
        }
    }

    // ---------- SFX ----------
    // Lấy âm lượng từ dữ liệu save rồi áp dụng; chạy khi cài đặt thay đổi.
    private void SyncFromSave()
    {
        // Lấy dữ liệu save hiện tại.
        var d = SaveManager.Instance.Data;
        // Clamp01 ép âm lượng vào khoảng 0..1.
        musicVolume = Mathf.Clamp01(d.musicVolume);
        sfxVolume = Mathf.Clamp01(d.sfxVolume);
        // Áp dụng ngay âm lượng mới cho nguồn nhạc.
        ApplyVolumes();
    }

    // Unity tự gọi khi object bị hủy: hủy đăng ký sự kiện để tránh lỗi.
    private void OnDestroy()
    {
        // Hủy đăng ký (-=) sự kiện đã đăng ký ở Awake.
        SaveManager.SettingsChanged -= SyncFromSave;
    }
    
    /// <summary>Phát hiệu ứng theo tên (tên file không có đuôi, ví dụ "coin").</summary>
    public void PlaySFX(string name, float pitchRandom = 0f)
    {
        // Đang tắt toàn bộ âm thanh thì không phát.
        if (muted) return;
        // Tìm âm thanh theo tên; TryGetValue trả false nếu không có (out var s nhận kết quả).
        if (!sfxMap.TryGetValue(name, out var s))
        {
            Debug.LogWarning($"[AudioManager] Không tìm thấy SFX: {name}");
            return;
        }

        // Chọn AudioSource kế tiếp theo kiểu xoay vòng.
        var src = sfxSources[nextSfx];
        // Phép % đưa chỉ số về 0 sau khi hết nguồn cuối.
        nextSfx = (nextSfx + 1) % sfxSources.Length;

        // Nếu pitchRandom > 0 thì đổi cao độ ngẫu nhiên quanh 1 (nghe tự nhiên hơn), không thì giữ 1.
        src.pitch = pitchRandom > 0f ? 1f + UnityEngine.Random.Range(-pitchRandom, pitchRandom) : 1f;
        // PlayOneShot cho phép phát chồng; âm lượng = âm lượng riêng × âm lượng SFX chung.
        src.PlayOneShot(s.clip, s.volume * sfxVolume);
    }

    /// <summary>Gọi tĩnh cho ngắn gọn: AudioManager.Play("jump").</summary>
    public static void Play(string name, float pitchRandom = 0f)
    {
        if (Instance != null) Instance.PlaySFX(name, pitchRandom);
    }

    // ---------- Nhạc nền ----------
    /// <summary>Phát nhạc nền (tự chuyển mượt). loop=false cho jingle như "jingle_victory".</summary>
    public void PlayMusic(string name, bool loop = true)
    {
        // Tìm nhạc theo tên; không có thì cảnh báo và dừng.
        if (!musicMap.TryGetValue(name, out var m))
        {
            Debug.LogWarning($"[AudioManager] Không tìm thấy nhạc: {name}");
            return;
        }
        if (currentMusic == name && musicSource.isPlaying) return; // đang phát rồi

        // Ghi nhớ bài nhạc đang phát.
        currentMusic = name;
        // Dừng hiệu ứng chuyển nhạc đang chạy dở (nếu có) để khỏi chồng nhau.
        if (musicRoutine != null) StopCoroutine(musicRoutine);
        // Chạy coroutine chuyển nhạc, lưu lại để có thể dừng sau.
        musicRoutine = StartCoroutine(SwitchMusic(m, loop));
    }

    // Tắt nhạc nền bằng cách giảm âm lượng dần rồi dừng.
    public void StopMusic()
    {
        // Xóa tên bài đang phát.
        currentMusic = null;
        // Dừng hiệu ứng chuyển nhạc đang chạy dở (nếu có).
        if (musicRoutine != null) StopCoroutine(musicRoutine);
        // Chạy coroutine giảm dần rồi dừng.
        musicRoutine = StartCoroutine(FadeOutAndStop());
    }

    // Tạm dừng nhạc nền.
    public void PauseMusic() => musicSource.Pause();
    // Tiếp tục phát nhạc nền đã tạm dừng.
    public void ResumeMusic() => musicSource.UnPause();

    // Coroutine: giảm dần nhạc cũ rồi phát và tăng dần nhạc mới.
    private IEnumerator SwitchMusic(Sound next, bool loop)
    {
        // giảm dần nhạc cũ
        // Nhớ âm lượng hiện tại làm mốc bắt đầu giảm.
        float startVol = musicSource.volume;
        // Vòng lặp theo thời gian t, chạy khi chưa hết musicFadeTime và nhạc đang phát (unscaledDeltaTime: không bị ảnh hưởng bởi timeScale).
        for (float t = 0; t < musicFadeTime && musicSource.isPlaying; t += Time.unscaledDeltaTime)
        {
            // Lerp nội suy âm lượng từ startVol về 0 theo tỉ lệ t / musicFadeTime.
            musicSource.volume = Mathf.Lerp(startVol, 0f, t / musicFadeTime);
            // Chờ sang khung hình kế tiếp.
            yield return null;
        }

        // Dừng nhạc cũ, đổi sang clip mới rồi phát.
        musicSource.Stop();
        musicSource.clip = next.clip;
        musicSource.loop = loop;
        musicSource.Play();

        // tăng dần nhạc mới
        // Âm lượng đích của bài mới.
        float target = TargetMusicVolume(next);
        for (float t = 0; t < musicFadeTime; t += Time.unscaledDeltaTime)
        {
            // Lerp nội suy âm lượng từ 0 lên target.
            musicSource.volume = Mathf.Lerp(0f, target, t / musicFadeTime);
            yield return null;
        }
        // Đặt đúng giá trị cuối để tránh sai số.
        musicSource.volume = target;
        // Đánh dấu coroutine đã chạy xong.
        musicRoutine = null;
    }

    // Coroutine: giảm âm lượng nhạc về 0 rồi dừng hẳn.
    private IEnumerator FadeOutAndStop()
    {
        // Nhớ âm lượng hiện tại làm mốc bắt đầu giảm.
        float startVol = musicSource.volume;
        // Vòng lặp giảm dần theo thời gian t.
        for (float t = 0; t < musicFadeTime; t += Time.unscaledDeltaTime)
        {
            // Lerp nội suy âm lượng từ startVol về 0.
            musicSource.volume = Mathf.Lerp(startVol, 0f, t / musicFadeTime);
            yield return null;
        }
        // Giảm hết thì dừng hẳn nhạc.
        musicSource.Stop();
        // Đánh dấu coroutine đã chạy xong.
        musicRoutine = null;
    }

    // Tính âm lượng nhạc đích (bằng 0 nếu đang tắt tiếng).
    // Đang tắt tiếng (muted hoặc musicMuted) thì 0, ngược lại = âm lượng chung × âm lượng riêng của bài.
    private float TargetMusicVolume(Sound m) => (muted || musicMuted) ? 0f : musicVolume * m.volume;

    // ---------- Âm lượng / tắt tiếng ----------
    // Đặt âm lượng nhạc (0..1), lưu PlayerPrefs và áp dụng ngay.
    public void SetMusicVolume(float v)
    {
        musicVolume = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(KeyMusicVol, musicVolume);
        ApplyVolumes();
    }

    // Đặt âm lượng hiệu ứng (0..1) và lưu PlayerPrefs.
    public void SetSfxVolume(float v)
    {
        sfxVolume = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(KeySfxVol, sfxVolume);
    }

    // Tắt/bật toàn bộ âm thanh, lưu lại và áp dụng ngay.
    public void SetMuted(bool value)
    {
        muted = value;
        // PlayerPrefs không lưu bool nên lưu 1 (tắt) hoặc 0 (bật).
        PlayerPrefs.SetInt(KeyMuted, muted ? 1 : 0);
        ApplyVolumes();
    }

    // Đảo trạng thái tắt/bật toàn bộ âm thanh.
    public void ToggleMute() => SetMuted(!muted);

    /// <summary>Bật/tắt riêng nhạc nền (hiệu ứng âm thanh vẫn phát).</summary>
    public void SetMusicMuted(bool value)
    {
        musicMuted = value;
        // Lưu bool dưới dạng 1 hoặc 0.
        PlayerPrefs.SetInt(KeyMusicMuted, musicMuted ? 1 : 0);
        ApplyVolumes();
    }

    // Đảo trạng thái tắt/bật riêng nhạc nền.
    public void ToggleMusicMute() => SetMusicMuted(!musicMuted);

    // Áp dụng âm lượng hiện tại (và trạng thái tắt tiếng) cho nguồn phát nhạc.
    private void ApplyVolumes()
    {
        // Chưa tạo nguồn phát nhạc thì thoát.
        if (musicSource == null) return;
        // mv = hệ số âm lượng riêng của bài đang phát (mặc định 1).
        float mv = 1f;
        // Nếu có bài đang phát và tìm thấy trong từ điển thì lấy âm lượng riêng của nó.
        if (!string.IsNullOrEmpty(currentMusic) && musicMap.TryGetValue(currentMusic, out var m)) mv = m.volume;
        // Tắt tiếng thì 0, ngược lại = âm lượng nhạc × hệ số riêng.
        musicSource.volume = (muted || musicMuted) ? 0f : musicVolume * mv;
    }

    // ---------- Tự động điền danh sách (chỉ trong Editor) ----------
#if UNITY_EDITOR
    [ContextMenu("Tự động tìm âm thanh trong thư mục")]
    // Chỉ trong Editor: tự quét thư mục và điền danh sách sfx/music.
    private void AutoFill()
    {
        sfx = LoadFolder(sfxFolder, 1f);
        music = LoadFolder(musicFolder, 1f);
        // Đánh dấu object đã thay đổi để Unity lưu lại thay đổi.
        EditorUtility.SetDirty(this);
        Debug.Log($"[AudioManager] Đã nạp {sfx.Count} SFX và {music.Count} nhạc.");
    }

    // Chỉ trong Editor: nạp mọi AudioClip trong thư mục thành danh sách Sound (ưu tiên .ogg nếu trùng tên).
    private static List<Sound> LoadFolder(string folder, float vol)
    {
        var result = new Dictionary<string, Sound>();
        // Tìm mọi AudioClip trong thư mục (trả về các GUID).
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
        {
            // Đổi GUID thành đường dẫn rồi nạp clip.
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) continue;

            // trùng tên (wav/ogg/mp3) thì ưu tiên .ogg
            bool isOgg = path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase);
            // Trùng tên mà file này không phải .ogg thì bỏ qua.
            if (result.ContainsKey(clip.name) && !isOgg) continue;
            // Thêm hoặc ghi đè vào từ điển theo tên clip.
            result[clip.name] = new Sound { name = clip.name, clip = clip, volume = vol };
        }
        return new List<Sound>(result.Values);
    }
// Hết khối #if UNITY_EDITOR.
#endif
}