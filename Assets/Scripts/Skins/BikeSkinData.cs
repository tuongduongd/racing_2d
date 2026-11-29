using UnityEngine;

namespace RacingGame
{
    /// <summary>
    /// 4 chủ đề skin thương hiệu tài xế công nghệ trong game.
    /// </summary>
    public enum DriverBrandSkin
    {
        XanhSM = 0,
        ShopeeFood = 1,
        Grab = 2,
        Ahamove = 3
    }

    /// <summary>
    /// ScriptableObject lưu trữ dữ liệu của một Skin xe/tài xế (Xanh SM, Shopee Food, Grab, Ahamove).
    /// Cho phép kéo thả Material, Texture2D, hoặc Sprite trực tiếp trong Unity Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "BikeSkinData", menuName = "RacingGame/Bike Skin Data")]
    public class BikeSkinData : ScriptableObject
    {
        [Header("Định danh thương hiệu")]
        [SerializeField] private DriverBrandSkin skinId = DriverBrandSkin.XanhSM;
        [SerializeField] private string displayName = "Xanh Điện";
        [SerializeField] private string tagline = "Thuần điện xanh ngọc";

        [Header("Bảng màu chủ đạo (Áo khoác / Thân xe / Mũ bảo hiểm)")]
        [SerializeField] private Color primaryColor = new Color(0.00f, 0.72f, 0.71f);
        [SerializeField] private Color secondaryColor = new Color(0.92f, 0.98f, 0.98f);
        [SerializeField] private Color helmetColor = new Color(0.00f, 0.64f, 0.65f);

        [Header("Tài nguyên đồ họa (Gắn Material / Texture / Sprite tại đây)")]
        [Tooltip("Material tùy chỉnh cho xe/nhân vật (để trống nếu dùng material mặc định).")]
        [SerializeField] private Material customMaterial;

        [Tooltip("Texture2D tùy chỉnh cho xe/nhân vật (tự động tạo Sprite nếu chưa gắn Custom Sprite).")]
        [SerializeField] private Texture2D customTexture;

        [Tooltip("Sprite tùy chỉnh hiển thị cho xe trong game và ở sảnh chờ.")]
        [SerializeField] private Sprite customSprite;

        [Tooltip("Sprite icon/logo thương hiệu hiển thị trên thẻ chọn skin ở sảnh chờ.")]
        [SerializeField] private Sprite customLogoSprite;

        [Header("Bộ Sprite Nhiều Pose (Góc Nhìn Sau Lưng - Multi-Pose)")]
        [SerializeField] private Sprite uprightSprite;
        [SerializeField] private Sprite leanLeft1Sprite;
        [SerializeField] private Sprite leanLeft2Sprite;
        [SerializeField] private Sprite leanRight1Sprite;
        [SerializeField] private Sprite leanRight2Sprite;
        [SerializeField] private Sprite kickLeftSprite;
        [SerializeField] private Sprite hitStaggerSprite;

        private Sprite _runtimeTextureSprite;
        private Texture2D _cachedTextureSource;

        public DriverBrandSkin SkinId => skinId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? skinId.ToString() : displayName;
        public string Tagline => tagline ?? string.Empty;
        public Color PrimaryColor => primaryColor;
        public Color SecondaryColor => secondaryColor;
        public Color HelmetColor => helmetColor;
        public Material CustomMaterial => customMaterial;
        public Texture2D CustomTexture => customTexture;
        public Sprite CustomSprite => customSprite;
        public Sprite CustomLogoSprite => customLogoSprite;
        public Sprite UprightSprite => uprightSprite;
        public Sprite LeanLeft1Sprite => leanLeft1Sprite;
        public Sprite LeanLeft2Sprite => leanLeft2Sprite;
        public Sprite LeanRight1Sprite => leanRight1Sprite;
        public Sprite LeanRight2Sprite => leanRight2Sprite;
        public Sprite KickLeftSprite => kickLeftSprite;
        public Sprite HitStaggerSprite => hitStaggerSprite;
        public bool HasMultiPoseSprites => uprightSprite != null;

        public void ConfigureValues(
            DriverBrandSkin id,
            string nameText,
            string taglineText,
            Color primary,
            Color secondary,
            Color helmet,
            Material material = null,
            Texture2D texture = null,
            Sprite sprite = null,
            Sprite logoSprite = null)
        {
            skinId = id;
            displayName = nameText;
            tagline = taglineText;
            primaryColor = primary;
            secondaryColor = secondary;
            helmetColor = helmet;
            customMaterial = material;
            customTexture = texture;
            customSprite = sprite;
            customLogoSprite = logoSprite;
            _cachedTextureSource = null;
            _runtimeTextureSprite = null;
        }

        public void SetCustomAssets(Material material, Texture2D texture, Sprite sprite = null)
        {
            customMaterial = material;
            customTexture = texture;
            customSprite = sprite;
            _cachedTextureSource = null;
            _runtimeTextureSprite = null;
        }

        public void SetMultiPoseSprites(
            Sprite upright,
            Sprite leanLeft1,
            Sprite leanLeft2,
            Sprite leanRight1,
            Sprite leanRight2,
            Sprite kickLeft,
            Sprite hitStagger = null)
        {
            uprightSprite = upright;
            leanLeft1Sprite = leanLeft1;
            leanLeft2Sprite = leanLeft2;
            leanRight1Sprite = leanRight1;
            leanRight2Sprite = leanRight2;
            kickLeftSprite = kickLeft;
            hitStaggerSprite = hitStagger;
        }

        public BikeSpriteSet GetMultiPoseSpriteSet() => BikePaletteSwapper.GetOrCreateSet(this);

        /// <summary>
        /// Trả về Sprite tùy chỉnh nếu người dùng đã gắn Custom Sprite hoặc Custom Texture2D;
        /// trả về null nếu dùng bộ sprite procedural theo màu thương hiệu.
        /// </summary>
        public Sprite GetOverrideSprite()
        {
            if (customSprite != null)
            {
                return customSprite;
            }

            if (customTexture != null)
            {
                if (_runtimeTextureSprite == null || _cachedTextureSource != customTexture)
                {
                    _cachedTextureSource = customTexture;
                    _runtimeTextureSprite = Sprite.Create(
                        customTexture,
                        new Rect(0f, 0f, customTexture.width, customTexture.height),
                        new Vector2(0.5f, 0.08f),
                        Mathf.Max(16f, customTexture.width * 0.5f));
                }
                return _runtimeTextureSprite;
            }

            return null;
        }

        /// <summary>
        /// Khởi tạo dữ liệu chuẩn cho 4 thương hiệu: Xanh SM, Shopee Food, Grab, Ahamove.
        /// </summary>
        public static BikeSkinData CreateDefault(DriverBrandSkin brand)
        {
            BikeSkinData data = CreateInstance<BikeSkinData>();
            data.name = $"Skin_{brand}";

            switch (brand)
            {
                case DriverBrandSkin.XanhSM:
                    data.ConfigureValues(
                        DriverBrandSkin.XanhSM,
                        "Xanh Điện",
                        "Thuần điện xanh ngọc",
                        primary: new Color(0.00f, 0.72f, 0.71f),   // #00B8B5 Xanh ngọc đặc trưng
                        secondary: new Color(0.90f, 0.99f, 0.99f), // Trắng xanh sáng
                        helmet: new Color(0.00f, 0.62f, 0.64f));
                    break;

                case DriverBrandSkin.ShopeeFood:
                    data.ConfigureValues(
                        DriverBrandSkin.ShopeeFood,
                        "Giao Nhanh Cam",
                        "Chiến thần đơn cam",
                        primary: new Color(0.93f, 0.30f, 0.18f),   // #EE4D2D Cam đỏ
                        secondary: new Color(1.00f, 0.93f, 0.88f), // Trắng kem cam
                        helmet: new Color(0.93f, 0.30f, 0.18f));
                    break;

                case DriverBrandSkin.Grab:
                    data.ConfigureValues(
                        DriverBrandSkin.Grab,
                        "Tốc Hành Xanh",
                        "Tia chớp xanh lá",
                        primary: new Color(0.00f, 0.69f, 0.31f),   // #00B14F Xanh lá
                        secondary: new Color(0.90f, 0.98f, 0.92f), // Trắng xanh lá
                        helmet: new Color(0.00f, 0.58f, 0.25f));
                    break;

                case DriverBrandSkin.Ahamove:
                    data.ConfigureValues(
                        DriverBrandSkin.Ahamove,
                        "Siêu Tốc Đêm",
                        "Biệt đội giao thần tốc",
                        primary: new Color(0.96f, 0.50f, 0.13f),   // #F57E20 Cam đậm
                        secondary: new Color(0.11f, 0.21f, 0.36f), // #1B365D Xanh than
                        helmet: new Color(0.11f, 0.21f, 0.36f));
                    break;
            }

            return data;
        }
    }
}
