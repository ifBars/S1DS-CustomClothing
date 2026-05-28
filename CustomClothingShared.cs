using System.Security.Cryptography;
using System.Text;
using MelonLoader;
using MelonLoader.Utils;
using Newtonsoft.Json;
using S1API.Items;
using S1API.Rendering;
using UnityEngine;

namespace S1DSMod.CustomClothing
{
    internal enum CustomClothingAssetKind
    {
        Accessory = 0,
        BodyLayer = 1
    }

    internal sealed class CustomClothingManifest
    {
        public int Version { get; set; } = 1;

        public string ManifestHash { get; set; } = string.Empty;

        public List<CustomClothingManifestEntry> Entries { get; set; } = new List<CustomClothingManifestEntry>();
    }

    internal sealed class CustomClothingManifestEntry
    {
        public string Id { get; set; } = string.Empty;
        public string BaseItemId { get; set; } = string.Empty;
        public string BaseAssetPath { get; set; } = string.Empty;
        public string AssetPath { get; set; } = string.Empty;
        public CustomClothingAssetKind AssetKind { get; set; }
        public string ContentHash { get; set; } = string.Empty;
        public string IconContentHash { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public float BasePurchasePrice { get; set; }
        public float ResellMultiplier { get; set; }
        public bool Colorable { get; set; }
        public int DefaultColor { get; set; }
        public int Slot { get; set; }
        public int ApplicationType { get; set; }
        public List<int> BlockedSlots { get; set; } = new List<int>();
        public List<string> ShopNames { get; set; } = new List<string>();
    }

    internal sealed class CustomClothingAssetPayload
    {
        public string Id { get; set; } = string.Empty;
        public string ContentHash { get; set; } = string.Empty;
        public string TextureBase64 { get; set; } = string.Empty;
        public string IconContentHash { get; set; } = string.Empty;
        public string IconBase64 { get; set; } = string.Empty;
    }

    internal sealed class CustomClothingManifestResponse
    {
        public bool Success { get; set; }
        public string Error { get; set; } = string.Empty;
        public CustomClothingManifest? Manifest { get; set; }
    }

    internal sealed class CustomClothingAssetResponse
    {
        public bool Success { get; set; }
        public string Error { get; set; } = string.Empty;
        public CustomClothingAssetPayload? Asset { get; set; }
    }

    internal sealed class CustomClothingRuntimeEntry
    {
        public CustomClothingRuntimeEntry(CustomClothingManifestEntry manifestEntry, byte[] textureBytes, byte[]? iconBytes)
        {
            ManifestEntry = manifestEntry ?? throw new ArgumentNullException(nameof(manifestEntry));
            TextureBytes = textureBytes ?? throw new ArgumentNullException(nameof(textureBytes));
            IconBytes = iconBytes;
        }

        public CustomClothingManifestEntry ManifestEntry { get; }

        [JsonIgnore]
        public byte[] TextureBytes { get; }

        [JsonIgnore]
        public byte[]? IconBytes { get; }
    }

    internal static class CustomClothingPaths
    {
        public static string AuthoringRoot => Path.Combine(MelonEnvironment.UserDataDirectory, "CustomClothing");

        public static string CacheRoot => Path.Combine(MelonEnvironment.UserDataDirectory, "DedicatedServerMod", "CustomClothingCache");

        public static string NormalizeResourcePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            return path.Replace('\\', '/').Trim('/');
        }

        public static string BuildRuntimeAssetPath(string canonicalTemplatePath, string variantSlug)
        {
            return $"DedicatedServerMod/CustomClothing/{NormalizeResourcePath(canonicalTemplatePath)}/{variantSlug}".Trim('/');
        }

        public static string BuildServerCacheDirectory(string host, int port, string manifestHash)
        {
            string endpointHash = CustomClothingHashUtility.ComputeSha256(Encoding.UTF8.GetBytes($"{host}:{port}".ToLowerInvariant()));
            return Path.Combine(CacheRoot, ShortenHash(endpointHash), ShortenHash(manifestHash));
        }

        public static string ShortenHash(string hash, int length = 16)
        {
            if (string.IsNullOrWhiteSpace(hash))
            {
                return "default";
            }

            string normalized = hash.Trim().ToLowerInvariant();
            return normalized.Length <= length ? normalized : normalized.Substring(0, length);
        }
    }

    internal static class CustomClothingHashUtility
    {
        public static string ComputeSha256(byte[] content)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            using SHA256 sha256 = SHA256.Create();
            byte[] hash = sha256.ComputeHash(content);
            StringBuilder builder = new StringBuilder(hash.Length * 2);
            foreach (byte value in hash)
            {
                builder.Append(value.ToString("x2"));
            }

            return builder.ToString();
        }

        public static string ComputeManifestHash(IEnumerable<CustomClothingManifestEntry> entries)
        {
            List<CustomClothingManifestEntry> orderedEntries = (entries ?? Enumerable.Empty<CustomClothingManifestEntry>())
                .OrderBy(entry => entry.Id, StringComparer.Ordinal)
                .ToList();

            string json = JsonConvert.SerializeObject(orderedEntries);
            return ComputeSha256(Encoding.UTF8.GetBytes(json));
        }
    }

    internal sealed class CustomClothingTemplateCatalog
    {
        private readonly Dictionary<string, CustomClothingTemplateDefinition> _templates =
            new Dictionary<string, CustomClothingTemplateDefinition>(StringComparer.OrdinalIgnoreCase);

        public static CustomClothingTemplateCatalog Build()
        {
            CustomClothingTemplateCatalog catalog = new CustomClothingTemplateCatalog();
            foreach (ItemDefinition definition in ItemManager.GetAllItemDefinitions())
            {
                if (definition is not ClothingItemDefinition clothingDefinition)
                {
                    continue;
                }

                string assetPath = CustomClothingPaths.NormalizeResourcePath(clothingDefinition.ClothingAssetPath);
                if (string.IsNullOrWhiteSpace(assetPath))
                {
                    continue;
                }

                catalog._templates[assetPath] = new CustomClothingTemplateDefinition(
                    clothingDefinition.ID,
                    clothingDefinition.Name,
                    clothingDefinition.Description,
                    assetPath,
                    clothingDefinition.ApplicationType == ClothingApplicationType.Accessory
                        ? CustomClothingAssetKind.Accessory
                        : CustomClothingAssetKind.BodyLayer,
                    (int)clothingDefinition.Slot,
                    (int)clothingDefinition.ApplicationType,
                    clothingDefinition.Colorable,
                    (int)clothingDefinition.DefaultColor,
                    clothingDefinition.SlotsToBlock.Select(slot => (int)slot).ToList(),
                    clothingDefinition.BasePurchasePrice,
                    clothingDefinition.ResellMultiplier);
            }

            return catalog;
        }

        public bool TryResolve(string assetPath, out CustomClothingTemplateDefinition template)
        {
            return _templates.TryGetValue(CustomClothingPaths.NormalizeResourcePath(assetPath), out template);
        }
    }

    internal sealed class CustomClothingTemplateDefinition
    {
        public CustomClothingTemplateDefinition(
            string baseItemId,
            string baseName,
            string baseDescription,
            string assetPath,
            CustomClothingAssetKind assetKind,
            int slot,
            int applicationType,
            bool colorable,
            int defaultColor,
            List<int> blockedSlots,
            float basePurchasePrice,
            float resellMultiplier)
        {
            BaseItemId = baseItemId;
            BaseName = baseName;
            BaseDescription = baseDescription;
            AssetPath = assetPath;
            AssetKind = assetKind;
            Slot = slot;
            ApplicationType = applicationType;
            Colorable = colorable;
            DefaultColor = defaultColor;
            BlockedSlots = blockedSlots ?? new List<int>();
            BasePurchasePrice = basePurchasePrice;
            ResellMultiplier = resellMultiplier;
        }

        public string BaseItemId { get; }
        public string BaseName { get; }
        public string BaseDescription { get; }
        public string AssetPath { get; }
        public CustomClothingAssetKind AssetKind { get; }
        public int Slot { get; }
        public int ApplicationType { get; }
        public bool Colorable { get; }
        public int DefaultColor { get; }
        public List<int> BlockedSlots { get; }
        public float BasePurchasePrice { get; }
        public float ResellMultiplier { get; }
    }

    internal sealed class CustomClothingRuntimeRegistrar
    {
        private readonly MelonLogger.Instance _logger;

        public CustomClothingRuntimeRegistrar(MelonLogger.Instance logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public bool Register(CustomClothingRuntimeEntry runtimeEntry)
        {
            if (runtimeEntry == null)
            {
                throw new ArgumentNullException(nameof(runtimeEntry));
            }

            CustomClothingManifestEntry manifestEntry = runtimeEntry.ManifestEntry;
            Texture2D? clothingTexture = CreateTexture(runtimeEntry.TextureBytes, manifestEntry.Id, FilterMode.Bilinear);
            if (clothingTexture == null)
            {
                _logger.Warning($"Custom clothing '{manifestEntry.Id}' texture could not be decoded.");
                return false;
            }

            bool assetRegistered = manifestEntry.AssetKind switch
            {
                CustomClothingAssetKind.Accessory => RegisterAccessory(manifestEntry, clothingTexture),
                CustomClothingAssetKind.BodyLayer => AvatarLayerFactory.CreateAndRegisterAvatarLayer(
                    manifestEntry.BaseAssetPath,
                    manifestEntry.AssetPath,
                    manifestEntry.Name,
                    clothingTexture),
                _ => false
            };

            if (!assetRegistered)
            {
                _logger.Warning($"Custom clothing '{manifestEntry.Id}' asset registration failed.");
                return false;
            }

            Sprite? icon = null;
            if (runtimeEntry.IconBytes != null && runtimeEntry.IconBytes.Length > 0)
            {
                Texture2D? iconTexture = CreateTexture(runtimeEntry.IconBytes, $"{manifestEntry.Id}_icon", FilterMode.Bilinear);
                if (iconTexture != null)
                {
                    icon = Sprite.Create(iconTexture, new Rect(0f, 0f, iconTexture.width, iconTexture.height), new Vector2(0.5f, 0.5f), 100f);
                    UnityEngine.Object.DontDestroyOnLoad(icon);
                    icon.hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
            }

            return CreateOrUpdateItemDefinition(manifestEntry, icon);
        }

        private static Texture2D? CreateTexture(byte[]? bytes, string name, FilterMode filterMode)
        {
            if (bytes == null || bytes.Length == 0)
            {
                return null;
            }

            Texture2D texture = new Texture2D(2, 2, TextureFormat.ARGB32, mipChain: false);
            if (!ImageConversion.LoadImage(texture, bytes, markNonReadable: false))
            {
                UnityEngine.Object.Destroy(texture);
                return null;
            }

            texture.name = name;
            texture.filterMode = filterMode;
            texture.wrapMode = TextureWrapMode.Clamp;
            UnityEngine.Object.DontDestroyOnLoad(texture);
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return texture;
        }

        private static bool RegisterAccessory(CustomClothingManifestEntry manifestEntry, Texture2D clothingTexture)
        {
            Dictionary<string, Texture2D> textureReplacements = new Dictionary<string, Texture2D>
            {
                ["_MainTex"] = clothingTexture,
                ["_BaseMap"] = clothingTexture,
                ["_Albedo"] = clothingTexture
            };

            return AccessoryFactory.CreateAndRegisterAccessory(
                manifestEntry.BaseAssetPath,
                manifestEntry.AssetPath,
                manifestEntry.Name,
                textureReplacements);
        }

        private bool CreateOrUpdateItemDefinition(CustomClothingManifestEntry manifestEntry, Sprite? icon)
        {
            ItemDefinition existingDefinition = ItemManager.GetItemDefinition(manifestEntry.Id);
            if (existingDefinition != null && existingDefinition is not ClothingItemDefinition)
            {
                _logger.Warning($"Custom clothing id '{manifestEntry.Id}' already exists but is not clothing.");
                return false;
            }

            if (existingDefinition is ClothingItemDefinition existingClothing)
            {
                existingClothing.Name = manifestEntry.Name;
                existingClothing.Description = manifestEntry.Description;
                existingClothing.ClothingAssetPath = manifestEntry.AssetPath;
                existingClothing.Colorable = manifestEntry.Colorable;
                existingClothing.DefaultColor = (ClothingColor)manifestEntry.DefaultColor;
                existingClothing.BasePurchasePrice = manifestEntry.BasePurchasePrice;
                existingClothing.ResellMultiplier = manifestEntry.ResellMultiplier;
                existingClothing.Slot = (ClothingSlot)manifestEntry.Slot;
                existingClothing.ApplicationType = (ClothingApplicationType)manifestEntry.ApplicationType;
                existingClothing.SlotsToBlock = manifestEntry.BlockedSlots.Select(slot => (ClothingSlot)slot).ToList();
                if (icon != null)
                {
                    existingClothing.Icon = icon;
                }

                return ValidateRegisteredItem(manifestEntry.Id);
            }

            ClothingItemDefinitionBuilder? builder = ClothingItemCreator.CloneFrom(manifestEntry.BaseItemId);
            if (builder == null)
            {
                _logger.Warning($"Failed to clone base clothing item '{manifestEntry.BaseItemId}' for '{manifestEntry.Id}'.");
                return false;
            }

            ClothingItemDefinition? clothingDefinition = builder
                .WithBasicInfo(manifestEntry.Id, manifestEntry.Name, manifestEntry.Description)
                .WithClothingAsset(manifestEntry.AssetPath)
                .WithSlot((ClothingSlot)manifestEntry.Slot)
                .WithApplicationType((ClothingApplicationType)manifestEntry.ApplicationType)
                .WithColorable(manifestEntry.Colorable)
                .WithDefaultColor((ClothingColor)manifestEntry.DefaultColor)
                .WithBlockedSlots(manifestEntry.BlockedSlots.Select(slot => (ClothingSlot)slot).ToArray())
                .WithPricing(manifestEntry.BasePurchasePrice, manifestEntry.ResellMultiplier)
                .Build();

            if (clothingDefinition == null)
            {
                return false;
            }

            if (icon != null)
            {
                clothingDefinition.Icon = icon;
            }

            return ValidateRegisteredItem(manifestEntry.Id);
        }

        private bool ValidateRegisteredItem(string itemId)
        {
            if (ItemManager.GetItemDefinition(itemId) is ClothingItemDefinition)
            {
                return true;
            }

            _logger.Warning($"Custom clothing '{itemId}' is not resolvable from the item registry after registration.");
            return false;
        }
    }
}
