using System;
using System.Collections.Generic;
using UnityEngine;

namespace NarutoGame.World
{
    public enum RegionWeatherType
    {
        Sun,
        Sand,
        DryRock,
        CloudPeak,
        DenseFog,
        Rain,
        Meadow,
        WaterfallMist,
        HotSpringSteam,
        DarkOvercast,
        Snow,
        WhirlpoolSea
    }

    [Serializable]
    public sealed class WorldRegionInfo
    {
        public string regionId;
        public string displayNameVi;
        public string subtitleVi;
        public bool isMajorVillage;
        public Vector3 unityCenter;       // Unity world meters: +X East, +Y Up, +Z North
        public Vector3 fastTravelPos;     // Exact safe spawn shrine position
        public Vector3 viewpointPos;      // High observation tower for Gate 4 Fog-of-War scan reveal
        public float regionRadius;
        public RegionWeatherType weather;
        public Color biomeColor;
        public string kageOrLeaderId;
        public string bossId;
    }

    /// <summary>
    /// Canonical Unity Coordinate Registry for the entire 4000x4000m Naruto Open World.
    /// Konoha is centered at (0, 0, 0), +Z is strictly North, +X is strictly East, +Y is Up.
    /// </summary>
    public static class WorldRegionCatalog
    {
        public const float WorldSizeMeters = 4000f;
        public const float WorldHalfExtent = 2000f;
        public const float ChunkSizeMeters = 250f;
        public const int GridCount = 16;

        static List<WorldRegionInfo> _all;

        public static IReadOnlyList<WorldRegionInfo> AllRegions => _all ??= BuildCatalog();

        public static WorldRegionInfo FindById(string id)
        {
            var list = AllRegions;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i].regionId, id, StringComparison.OrdinalIgnoreCase))
                    return list[i];
            return list[0];
        }

        public static WorldRegionInfo FindNearestRegion(Vector3 unityPos)
        {
            var list = AllRegions;
            WorldRegionInfo best = list[0];
            float bestD2 = float.MaxValue;
            for (int i = 0; i < list.Count; i++)
            {
                Vector2 d = new Vector2(unityPos.x - list[i].unityCenter.x, unityPos.z - list[i].unityCenter.z);
                float d2 = d.sqrMagnitude;
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    best = list[i];
                }
            }
            return best;
        }

        public static Vector2 WorldToMapUV(Vector3 unityPos)
        {
            return new Vector2(
                Mathf.Clamp01((unityPos.x + WorldHalfExtent) / WorldSizeMeters),
                Mathf.Clamp01((unityPos.z + WorldHalfExtent) / WorldSizeMeters)
            );
        }

        public static Vector3 MapUVToWorld(Vector2 uv, float y = 0f)
        {
            return new Vector3(
                uv.x * WorldSizeMeters - WorldHalfExtent,
                y,
                uv.y * WorldSizeMeters - WorldHalfExtent
            );
        }

        static List<WorldRegionInfo> BuildCatalog()
        {
            return new List<WorldRegionInfo>
            {
                new WorldRegionInfo
                {
                    regionId = "Konoha", displayNameVi = "Làng Lá (Konohagakure)", subtitleVi = "Hỏa Quốc • Trung tâm Nhẫn Giới",
                    isMajorVillage = true, unityCenter = new Vector3(0f, 1.6f, 0f),
                    fastTravelPos = new Vector3(0f, 2.0f, -145f), viewpointPos = new Vector3(0f, 78f, 130f),
                    regionRadius = 420f, weather = RegionWeatherType.Sun, biomeColor = new Color(0.28f, 0.68f, 0.32f),
                    kageOrLeaderId = "Tsunade", bossId = ""
                },
                new WorldRegionInfo
                {
                    regionId = "Suna", displayNameVi = "Làng Cát (Sunagakure)", subtitleVi = "Phong Quốc • Hẻm Núi Sa Mạc",
                    isMajorVillage = true, unityCenter = new Vector3(-1400f, 24f, -850f),
                    fastTravelPos = new Vector3(-1398f, 25f, -848f), viewpointPos = new Vector3(-1240f, 62f, -850f),
                    regionRadius = 320f, weather = RegionWeatherType.Sand, biomeColor = new Color(0.88f, 0.72f, 0.42f),
                    kageOrLeaderId = "Gaara", bossId = "Deidara"
                },
                new WorldRegionInfo
                {
                    regionId = "Iwa", displayNameVi = "Làng Đá (Iwagakure)", subtitleVi = "Thổ Quốc • Cao Nguyên Hẻm Đá",
                    isMajorVillage = true, unityCenter = new Vector3(-1250f, 149f, 1100f),
                    fastTravelPos = new Vector3(-1248f, 150f, 1102f), viewpointPos = new Vector3(-1250f, 185f, 1180f),
                    regionRadius = 310f, weather = RegionWeatherType.DryRock, biomeColor = new Color(0.76f, 0.48f, 0.34f),
                    kageOrLeaderId = "Onoki", bossId = "Sasori"
                },
                new WorldRegionInfo
                {
                    regionId = "Kumo", displayNameVi = "Làng Mây (Kumogakure)", subtitleVi = "Lôi Quốc • Đỉnh Núi Biển Mây",
                    isMajorVillage = true, unityCenter = new Vector3(1350f, 235f, 1200f),
                    fastTravelPos = new Vector3(1352f, 236f, 1202f), viewpointPos = new Vector3(1350f, 268f, 1245f),
                    regionRadius = 320f, weather = RegionWeatherType.CloudPeak, biomeColor = new Color(0.74f, 0.84f, 0.94f),
                    kageOrLeaderId = "A", bossId = ""
                },
                new WorldRegionInfo
                {
                    regionId = "Kiri", displayNameVi = "Làng Sương Mù (Kirigakure)", subtitleVi = "Thủy Quốc • Quần Đảo Sương Mù",
                    isMajorVillage = true, unityCenter = new Vector3(1500f, -6f, -950f),
                    fastTravelPos = new Vector3(1502f, -5f, -948f), viewpointPos = new Vector3(1500f, 28f, -980f),
                    regionRadius = 320f, weather = RegionWeatherType.DenseFog, biomeColor = new Color(0.36f, 0.66f, 0.72f),
                    kageOrLeaderId = "Mei", bossId = "Kisame"
                },
                new WorldRegionInfo
                {
                    regionId = "Ame", displayNameVi = "Làng Mưa (Amegakure)", subtitleVi = "Vũ Quốc • Tháp Thép Mưa Rơi",
                    isMajorVillage = true, unityCenter = new Vector3(-800f, 19f, 150f),
                    fastTravelPos = new Vector3(-798f, 20f, 152f), viewpointPos = new Vector3(-800f, 65f, 170f),
                    regionRadius = 290f, weather = RegionWeatherType.Rain, biomeColor = new Color(0.36f, 0.44f, 0.56f),
                    kageOrLeaderId = "Konan", bossId = "Pain"
                },
                new WorldRegionInfo
                {
                    regionId = "Iron", displayNameVi = "Thiết Quốc (Land of Iron)", subtitleVi = "Cực Bắc • Thành Trì Samurai Tuyết",
                    isMajorVillage = false, unityCenter = new Vector3(-100f, 166f, 1650f),
                    fastTravelPos = new Vector3(-98f, 167f, 1652f), viewpointPos = new Vector3(-100f, 196f, 1690f),
                    regionRadius = 260f, weather = RegionWeatherType.Snow, biomeColor = new Color(0.86f, 0.92f, 0.98f),
                    kageOrLeaderId = "", bossId = "Obito"
                },
                new WorldRegionInfo
                {
                    regionId = "Waves", displayNameVi = "Sóng Quốc (Land of Waves)", subtitleVi = "Đại Cầu Naruto & Cảng Biển",
                    isMajorVillage = false, unityCenter = new Vector3(950f, -6f, -350f),
                    fastTravelPos = new Vector3(952f, -5f, -348f), viewpointPos = new Vector3(980f, 14f, -350f),
                    regionRadius = 240f, weather = RegionWeatherType.DenseFog, biomeColor = new Color(0.32f, 0.62f, 0.76f),
                    kageOrLeaderId = "", bossId = ""
                },
                new WorldRegionInfo
                {
                    regionId = "Uzushio", displayNameVi = "Tàn Tích Uzushio", subtitleVi = "Di Tích Gia Tộc Uzumaki",
                    isMajorVillage = false, unityCenter = new Vector3(1050f, -6f, -780f),
                    fastTravelPos = new Vector3(1052f, -5f, -778f), viewpointPos = new Vector3(1050f, 18f, -780f),
                    regionRadius = 210f, weather = RegionWeatherType.WhirlpoolSea, biomeColor = new Color(0.68f, 0.34f, 0.36f),
                    kageOrLeaderId = "Kushina", bossId = ""
                },
                new WorldRegionInfo
                {
                    regionId = "Kusa", displayNameVi = "Làng Cỏ (Kusagakure)", subtitleVi = "Đồng Cỏ Cối Xay Gió",
                    isMajorVillage = false, unityCenter = new Vector3(-690f, 57f, 700f),
                    fastTravelPos = new Vector3(-688f, 58f, 702f), viewpointPos = new Vector3(-690f, 78f, 700f),
                    regionRadius = 220f, weather = RegionWeatherType.Meadow, biomeColor = new Color(0.46f, 0.76f, 0.38f),
                    kageOrLeaderId = "", bossId = ""
                },
                new WorldRegionInfo
                {
                    regionId = "Taki", displayNameVi = "Làng Thác (Takigakure)", subtitleVi = "Làng Ẩn Sau Màn Thác Lớn",
                    isMajorVillage = false, unityCenter = new Vector3(-250f, 89f, 1050f),
                    fastTravelPos = new Vector3(-248f, 90f, 1052f), viewpointPos = new Vector3(-250f, 118f, 1050f),
                    regionRadius = 220f, weather = RegionWeatherType.WaterfallMist, biomeColor = new Color(0.28f, 0.70f, 0.66f),
                    kageOrLeaderId = "", bossId = "Kakuzu"
                },
                new WorldRegionInfo
                {
                    regionId = "Yu", displayNameVi = "Làng Suối Nóng (Yugakure)", subtitleVi = "Suối Nước Nóng & Rừng Tre",
                    isMajorVillage = false, unityCenter = new Vector3(800f, 67f, 650f),
                    fastTravelPos = new Vector3(802f, 68f, 652f), viewpointPos = new Vector3(800f, 88f, 650f),
                    regionRadius = 220f, weather = RegionWeatherType.HotSpringSteam, biomeColor = new Color(0.76f, 0.64f, 0.54f),
                    kageOrLeaderId = "Jiraiya", bossId = "Hidan"
                },
                new WorldRegionInfo
                {
                    regionId = "Oto", displayNameVi = "Làng Âm Thanh (Otogakure)", subtitleVi = "Căn Cứ Bí Mật Trong Đồi",
                    isMajorVillage = false, unityCenter = new Vector3(350f, 85f, 900f),
                    fastTravelPos = new Vector3(352f, 86f, 902f), viewpointPos = new Vector3(350f, 112f, 900f),
                    regionRadius = 220f, weather = RegionWeatherType.DarkOvercast, biomeColor = new Color(0.46f, 0.38f, 0.58f),
                    kageOrLeaderId = "", bossId = "Orochimaru"
                },
                new WorldRegionInfo
                {
                    regionId = "Valley", displayNameVi = "Thung Lũng Tận Cùng", subtitleVi = "Tượng Đại Chiến Hashirama – Madara",
                    isMajorVillage = false, unityCenter = new Vector3(650f, 48f, 350f),
                    fastTravelPos = new Vector3(650f, 49f, 353f), viewpointPos = new Vector3(650f, 92f, 370f),
                    regionRadius = 240f, weather = RegionWeatherType.WaterfallMist, biomeColor = new Color(0.42f, 0.60f, 0.78f),
                    kageOrLeaderId = "Hashirama", bossId = "Madara"
                },
                new WorldRegionInfo
                {
                    regionId = "ForestOfDeath", displayNameVi = "Rừng Chết (Sân Tập 44)", subtitleVi = "Khu Rừng Sinh Tồn Konoha",
                    isMajorVillage = false, unityCenter = new Vector3(-210f, 8f, 115f),
                    fastTravelPos = new Vector3(-210f, 9f, 115f), viewpointPos = new Vector3(-210f, 38f, 115f),
                    regionRadius = 200f, weather = RegionWeatherType.Meadow, biomeColor = new Color(0.20f, 0.52f, 0.28f),
                    kageOrLeaderId = "", bossId = "Kabuto"
                }
            };
        }
    }
}
