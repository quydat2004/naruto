using System.Collections.Generic;
using NarutoGame.Characters;
using UnityEngine;

namespace NarutoGame.Combat
{
    internal enum Pattern
    {
        Shuriken, Flame, Crater, Lightning, Palm, Bind, Kick, Dome, Roll, Mind, Drill, Swarm,
        Blades, Ink, Barrier, Slash, Tree, Wood, Sphere, Flash, Chain, Jet, Sand, Thread,
        Cube, Lariat, Lava, BlackFire, Snake, Shark, Blast, Push, Paper, Vortex, Vanish
    }

    internal sealed class CounterTechnique
    {
        public readonly string Name;
        public readonly Pattern Shape;
        public readonly ChakraElement Element;
        public readonly Color Tint;
        public readonly float Range, Power;
        public readonly int Count;
        public bool Binds => Shape is Pattern.Bind or Pattern.Barrier or Pattern.Mind or Pattern.Chain
            or Pattern.Wood or Pattern.Tree or Pattern.Sand or Pattern.Thread or Pattern.Vortex;
        public bool Pushes => Shape is Pattern.Push or Pattern.Dome or Pattern.Crater or Pattern.Roll
            or Pattern.Kick or Pattern.Lariat;
        // Only the dome and repulsion wave expand from the caster. A kick
        // can cause knockback without acquiring a new target during travel.
        public bool Radial => Shape is Pattern.Push or Pattern.Dome;
        public float WarningRadius(Vector3 origin, Vector3 aim)
        {
            if (!Radial) return Shape == Pattern.Crater ? 2.6f : 1.24f;
            Vector3 delta = aim - origin;
            delta.y = 0;
            return Mathf.Min(Range, delta.magnitude + .35f);
        }

        public bool Reaches(Vector3 origin, Vector3 aim, Vector3 feet)
        {
            float radius = WarningRadius(origin, aim);
            var delta = Radial ? feet - origin : feet + Vector3.up - aim;
            if (Radial) delta.y = 0;
            return delta.sqrMagnitude <= radius * radius;
        }

        public bool Drains => Shape is Pattern.Swarm or Pattern.Shark;
        public float Travel => Shape switch
        {
            Pattern.Flash => .06f,
            Pattern.Blast or Pattern.Cube => .38f,
            Pattern.Jet or Pattern.Lightning or Pattern.Slash => .13f,
            _ => Range > 7 ? .27f : .17f
        };

        CounterTechnique(string name, Pattern shape, ChakraElement element, int rgb, float range, float power, int count)
        {
            Name = name;
            Shape = shape;
            Element = element;
            Tint = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            Range = range;
            Power = power;
            Count = count;
        }

        // IDs match CharacterRosterDatabase. The Sound captain is local to the six-village scene.
        static readonly Dictionary<string, CounterTechnique> Moves = new Dictionary<string, CounterTechnique>
        {
            ["Naruto"] = new CounterTechnique("Phong Độn · Rasenshuriken", Pattern.Shuriken, ChakraElement.Wind, 0x41dbff, 12f, 1.12f, 4),
            ["Sasuke"] = new CounterTechnique("Hỏa Độn · Hào Hỏa Cầu", Pattern.Flame, ChakraElement.Fire, 0xff5d19, 11f, 1.15f, 3),
            ["Sakura"] = new CounterTechnique("Quái lực · Phá địa", Pattern.Crater, ChakraElement.Medical, 0xff709a, 4.6f, 1.32f, 8),
            ["Kakashi"] = new CounterTechnique("Lôi Truyền", Pattern.Lightning, ChakraElement.Lightning, 0x63dfff, 9f, 1.12f, 2),
            ["Hinata"] = new CounterTechnique("Nhu Bộ Song Sư Quyền", Pattern.Palm, ChakraElement.Taijutsu, 0x4d89ff, 4.2f, 1.18f, 2),
            ["Shikamaru"] = new CounterTechnique("Ảnh Phùng Thuật", Pattern.Bind, ChakraElement.Shadow, 0x7157bd, 9f, .83f, 5),
            ["RockLee"] = new CounterTechnique("Mộc Diệp Toàn Phong", Pattern.Kick, ChakraElement.Taijutsu, 0x8bff78, 4.5f, 1.26f, 2),
            ["Neji"] = new CounterTechnique("Bát Quái Hồi Thiên", Pattern.Dome, ChakraElement.Taijutsu, 0xa6ecff, 5.6f, 1.04f, 5),
            ["Choji"] = new CounterTechnique("Nhục Đạn Chiến Xa", Pattern.Roll, ChakraElement.Taijutsu, 0xffb350, 6f, 1.22f, 4),
            ["Ino"] = new CounterTechnique("Tâm Chuyển Thân", Pattern.Mind, ChakraElement.Genjutsu, 0xf19cff, 10f, .74f, 3),
            ["Kiba"] = new CounterTechnique("Nha Thông Nha", Pattern.Drill, ChakraElement.Wind, 0xf2e5ba, 7f, 1.18f, 2),
            ["Shino"] = new CounterTechnique("Ký Hoại Trùng Cầu", Pattern.Swarm, ChakraElement.Shadow, 0x607047, 9f, .94f, 30),
            ["Tenten"] = new CounterTechnique("Song Thăng Long", Pattern.Blades, ChakraElement.Taijutsu, 0xffdba6, 12f, 1.07f, 12),
            ["Sai"] = new CounterTechnique("Siêu Thú Ngụy Họa", Pattern.Ink, ChakraElement.Shadow, 0x8ca6ba, 11f, 1.03f, 3),
            ["Iruka"] = new CounterTechnique("Kết giới trói buộc", Pattern.Barrier, ChakraElement.Shadow, 0xffbd56, 7f, .80f, 4),
            ["Asuma"] = new CounterTechnique("Phi Yến", Pattern.Slash, ChakraElement.Wind, 0x79ece4, 4.8f, 1.23f, 2),
            ["Kurenai"] = new CounterTechnique("Ma Huyễn · Thụ Phược Sát", Pattern.Tree, ChakraElement.Genjutsu, 0xd74481, 8f, .90f, 4),
            ["MightGuy"] = new CounterTechnique("Triêu Khổng Tước", Pattern.Palm, ChakraElement.Fire, 0xff6816, 6f, 1.28f, 9),
            ["Yamato"] = new CounterTechnique("Mộc Độn · Tứ Trụ Lao", Pattern.Wood, ChakraElement.Earth, 0x91bc54, 8f, .86f, 4),
            ["Tsunade"] = new CounterTechnique("Thiên Thủ Cước", Pattern.Crater, ChakraElement.Taijutsu, 0xffc642, 5.4f, 1.35f, 12),
            ["Jiraiya"] = new CounterTechnique("Siêu Đại Ngọc Rasengan", Pattern.Sphere, ChakraElement.Wind, 0x72caff, 5.2f, 1.30f, 7),
            ["Hiruzen"] = new CounterTechnique("Hỏa Long Viêm Đạn", Pattern.Flame, ChakraElement.Fire, 0xff9020, 10f, 1.10f, 5),
            ["Minato"] = new CounterTechnique("Phi Lôi Thần", Pattern.Flash, ChakraElement.Wind, 0xffdf46, 10f, 1.16f, 3),
            ["Kushina"] = new CounterTechnique("Kim Cương Phong Tỏa", Pattern.Chain, ChakraElement.Shadow, 0xff9931, 9f, .89f, 4),
            ["Hashirama"] = new CounterTechnique("Mộc Độn · Thụ Giới Giáng Đản", Pattern.Wood, ChakraElement.Earth, 0x74df6c, 10f, 1.06f, 9),
            ["Tobirama"] = new CounterTechnique("Thủy Độn · Thủy Đoạn Ba", Pattern.Jet, ChakraElement.Water, 0x40cfff, 13f, 1.11f, 3),
            ["Gaara"] = new CounterTechnique("Sa Phược Cữu", Pattern.Sand, ChakraElement.Earth, 0xe8ad58, 9f, 1.02f, 6),
            ["Temari"] = new CounterTechnique("Đại Liêm Dứu", Pattern.Slash, ChakraElement.Wind, 0x91ffda, 13f, 1.02f, 5),
            ["Kankuro"] = new CounterTechnique("Khôi Lỗi · Ô Nha", Pattern.Thread, ChakraElement.Earth, 0x76c6eb, 9f, .96f, 6),
            ["Onoki"] = new CounterTechnique("Trần Độn · Nguyên Giới Bác Ly", Pattern.Cube, ChakraElement.Earth, 0xdbfaff, 10f, 1.27f, 4),
            ["A"] = new CounterTechnique("Lôi Lê Nhiệt Đao", Pattern.Lariat, ChakraElement.Lightning, 0x478aff, 5.6f, 1.31f, 3),
            ["KillerBee"] = new CounterTechnique("Thất Kiếm Vũ", Pattern.Blades, ChakraElement.Taijutsu, 0xffc453, 6f, 1.25f, 7),
            ["Mei"] = new CounterTechnique("Dung Độn · Dung Quái", Pattern.Lava, ChakraElement.Fire, 0xff4e23, 9f, 1.12f, 8),
            ["Itachi"] = new CounterTechnique("Thiên Chiếu", Pattern.BlackFire, ChakraElement.Fire, 0x9d366a, 11f, 1.21f, 7),
            ["Orochimaru"] = new CounterTechnique("Tiềm Ảnh Đa Xà Thủ", Pattern.Snake, ChakraElement.Earth, 0xc985ed, 7.5f, 1.08f, 5),
            ["Kabuto"] = new CounterTechnique("Chakra Đao Giải Phẫu", Pattern.Slash, ChakraElement.Medical, 0x50ffd6, 4.4f, 1.10f, 3),
            ["Kisame"] = new CounterTechnique("Thủy Độn · Đại Giao Đạn", Pattern.Shark, ChakraElement.Water, 0x2684ef, 12f, 1.18f, 4),
            ["Deidara"] = new CounterTechnique("Đất sét nổ · C2", Pattern.Blast, ChakraElement.Earth, 0xffac27, 13f, 1.22f, 5),
            ["Sasori"] = new CounterTechnique("Sa Thiết Thời Vũ", Pattern.Blades, ChakraElement.Earth, 0x827fa1, 12f, 1.11f, 17),
            ["Hidan"] = new CounterTechnique("Tam Nhận Liêm", Pattern.Slash, ChakraElement.Taijutsu, 0xea253a, 6f, 1.20f, 3),
            ["Kakuzu"] = new CounterTechnique("Hỏa Độn · Đầu Khắc Khổ", Pattern.Flame, ChakraElement.Fire, 0xff3b0c, 11f, 1.22f, 7),
            ["Pain"] = new CounterTechnique("Thần La Thiên Chinh", Pattern.Push, ChakraElement.Wind, 0xdfc3ff, 9f, 1.20f, 4),
            ["Konan"] = new CounterTechnique("Phi Tiêu Giấy", Pattern.Paper, ChakraElement.Wind, 0xdeeaff, 12f, 1.04f, 14),
            ["Obito"] = new CounterTechnique("Thần Uy", Pattern.Vortex, ChakraElement.Genjutsu, 0xae62ff, 9f, 1.09f, 5),
            ["Madara"] = new CounterTechnique("Hỏa Độn · Hào Hỏa Diệt Khước", Pattern.Flame, ChakraElement.Fire, 0xff3915, 14f, 1.30f, 11),
            ["Konohamaru"] = new CounterTechnique("Rasengan", Pattern.Sphere, ChakraElement.Wind, 0x69c6ff, 4f, 1.16f, 3),
            ["Boruto"] = new CounterTechnique("Rasengan Ẩn Hình", Pattern.Vanish, ChakraElement.Lightning, 0xb0faff, 12f, 1.07f, 3),
            ["Sarada"] = new CounterTechnique("Thiên Điểu", Pattern.Lightning, ChakraElement.Lightning, 0x6b93ff, 5.5f, 1.22f, 5),
            ["Mitsuki"] = new CounterTechnique("Lôi Độn · Lôi Xà", Pattern.Snake, ChakraElement.Lightning, 0x91edff, 10f, 1.02f, 2),
            ["vs_sound_jonin"] = new CounterTechnique("Âm Ba Phản Kích", Pattern.Push, ChakraElement.Wind, 0xff4b32, 8f, 1.04f, 3),
        };

        public static CounterTechnique Find(string id) =>
            id != null && Moves.TryGetValue(id, out var move) ? move : null;
    }
}
