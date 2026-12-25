using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 一层楼的平面图：先走出一条从起点到首领的主路，再从主路上长岔路，最后补几处环路。
    /// 好东西放在岔路尽头，想直奔首领走主路就行，想多拿就得多打。
    /// </summary>
    public class FloorLayout
    {
        public class Node
        {
            public Vector2Int At;
            public RoomType Type = RoomType.Combat;
            public readonly Node[] Link = new Node[4];
            public int Depth;          // 离起点几间
            public bool Main;          // 在主路上
            public bool Ambush;        // 宝箱有埋伏，打开就关门
            public bool Flame;         // 精英房：给炉印；否则给宝箱
            public int Ways { get { int n = 0; foreach (Node l in Link) if (l != null) n++; return n; } }
        }

        public static readonly Vector2Int[] Dirs = { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };

        public readonly List<Node> All = new List<Node>();
        private readonly Dictionary<Vector2Int, Node> _at = new Dictionary<Vector2Int, Node>();
        public Node Start, Boss;

        /// <summary>一层有多少间（不算密室）。1.4 之前是 9–13 间，这里是它的三倍。</summary>
        public static int Size(ChamberId c) => 3 * Mathf.Clamp(9 + (int)c / 2, 9, 14);

        public static FloorLayout Make(ChamberId chamber)
        {
            int size = Size(chamber);
            for (int guard = 0; guard < 60; guard++)
            {
                var f = new FloorLayout();
                if (f.Trunk(Mathf.RoundToInt(size * 0.36f)) && f.Grow(size)) { f.Loops(size / 9); f.Fill(chamber); return f; }
            }
            var last = new FloorLayout(); // 正常走不到这里：一条直路
            last.Line(size);
            last.Fill(chamber);
            return last;
        }

        public Node Find(Vector2Int at) => _at.TryGetValue(at, out Node n) ? n : null;

        private Node Add(Vector2Int at, Node from, bool main)
        {
            var n = new Node { At = at, Main = main, Depth = from == null ? 0 : from.Depth + 1 };
            All.Add(n);
            _at[at] = n;
            if (from != null) Join(from, n);
            return n;
        }

        private static void Join(Node a, Node b)
        {
            for (int d = 0; d < 4; d++) if (a.At + Dirs[d] == b.At) { a.Link[d] = b; b.Link[(d + 2) % 4] = a; }
        }

        private int Touch(Vector2Int at) { int n = 0; foreach (Vector2Int d in Dirs) if (_at.ContainsKey(at + d)) n++; return n; }

        /// <summary>主路：大致朝一个方向走，会拐弯，不贴着自己绕圈。</summary>
        private bool Trunk(int length)
        {
            Node cur = Start = Add(Vector2Int.zero, null, true);
            float a = Random.Range(0f, Mathf.PI * 2f);
            var pull = new Vector2(Mathf.Cos(a) * 1.25f, Mathf.Sin(a));
            for (int i = 1; i < length; i++)
            {
                float sum = 0f;
                var w = new float[4];
                for (int d = 0; d < 4; d++)
                {
                    Vector2Int to = cur.At + Dirs[d];
                    if (_at.ContainsKey(to) || Touch(to) > 1 || Mathf.Abs(to.x) > 7 || Mathf.Abs(to.y) > 6) continue;
                    w[d] = Mathf.Max(0.18f, 0.85f + Vector2.Dot(pull, Dirs[d]) * 0.75f);
                    sum += w[d];
                }
                if (sum <= 0f) return false;
                float roll = Random.value * sum;
                int go = 0;
                for (int d = 0; d < 4; d++) { if (w[d] <= 0f) continue; go = d; roll -= w[d]; if (roll <= 0f) break; }
                cur = Add(cur.At + Dirs[go], cur, true);
                if (i % 4 == 0) { a += Random.Range(-0.9f, 0.9f); pull = new Vector2(Mathf.Cos(a) * 1.25f, Mathf.Sin(a)); }
            }
            Boss = cur;
            Boss.Type = RoomType.BossCrucible;
            Start.Type = RoomType.StartSanctuary;
            return true;
        }

        /// <summary>岔路：一次长一到三间，首领门前不长。</summary>
        private bool Grow(int size)
        {
            for (int guard = 0; guard < 900 && All.Count < size; guard++)
            {
                Node host = All[Random.Range(0, All.Count)];
                if (host == Boss || host.Ways >= (host == Start ? 2 : 3)) continue;
                for (int step = Random.Range(1, 4); step > 0 && All.Count < size; step--)
                {
                    int d = Random.Range(0, 4), tries = 0;
                    while (tries < 4 && Bad(host.At + Dirs[d])) { d = (d + 1) % 4; tries++; }
                    if (tries == 4) break;
                    host = Add(host.At + Dirs[d], host, false);
                }
            }
            return All.Count == size;
        }

        private bool Bad(Vector2Int to) => _at.ContainsKey(to) || Mathf.Abs(to.x) > 7 || Mathf.Abs(to.y) > 6 || (to - Boss.At).sqrMagnitude == 1;

        /// <summary>环路：把挨着却不通、绕过去很远的两间打通，回头路少一点。不给去首领抄近道。</summary>
        private void Loops(int want)
        {
            var pairs = new List<(Node a, Node b)>();
            foreach (Node n in All)
                for (int d = 0; d < 2; d++)
                {
                    Node m = Find(n.At + Dirs[d]);
                    if (m == null || n.Link[d] != null || n == Boss || m == Boss || Mathf.Abs(n.Depth - m.Depth) > 4 || (n.Main && m.Main)) continue;
                    pairs.Add((n, m));
                }
            Mix(pairs);
            foreach (var (a, b) in pairs)
            {
                if (want <= 0) break;
                if (a.Ways >= 4 || b.Ways >= 4 || Far(a, b) < 5) continue;
                Join(a, b);
                want--;
            }
        }

        /// <summary>两间之间最少走几间。</summary>
        public int Far(Node a, Node b)
        {
            var seen = new Dictionary<Node, int> { [a] = 0 };
            var line = new Queue<Node>();
            line.Enqueue(a);
            while (line.Count > 0)
            {
                Node n = line.Dequeue();
                if (n == b) return seen[n];
                foreach (Node m in n.Link) if (m != null && !seen.ContainsKey(m)) { seen[m] = seen[n] + 1; line.Enqueue(m); }
            }
            return 99;
        }

        private void Line(int size)
        {
            Node cur = Start = Add(Vector2Int.zero, null, true);
            for (int i = 1; i < size; i++) cur = Add(new Vector2Int((i / 6) % 2 == 0 ? i % 6 : 5 - i % 6, i / 6), cur, true);
            Boss = cur;
            Boss.Type = RoomType.BossCrucible;
            Start.Type = RoomType.StartSanctuary;
        }

        // ---------------------------------------------------------------- 每间放什么
        private void Fill(ChamberId chamber)
        {
            bool big = All.Count >= 33;
            var ends = new List<Node>();   // 岔路尽头
            var side = new List<Node>();   // 岔路中间
            var road = new List<Node>();   // 主路
            foreach (Node n in All)
            {
                if (n == Start || n == Boss) continue;
                if (n.Main) road.Add(n); else if (n.Ways == 1) ends.Add(n); else side.Add(n);
            }
            Mix(ends);
            Mix(side);
            ends.Sort((a, b) => b.Depth.CompareTo(a.Depth)); // 越深的尽头越值钱

            Node Take(params List<Node>[] from)
            {
                foreach (List<Node> l in from) if (l.Count > 0) { Node n = l[0]; l.RemoveAt(0); return n; }
                return null;
            }
            void Put(RoomType t, params List<Node>[] from) { Node n = Take(from); if (n != null) n.Type = t; }

            // 宝箱一层只有两只：一只要钥匙，一只有埋伏
            for (int i = 0; i < 2; i++)
            {
                Node n = Take(ends, side);
                if (n == null) break;
                n.Type = RoomType.TreasureChest;
                n.Ambush = i > 0;
            }
            // 精英：一间拦在去首领的路上，给炉印；其余看着岔路，给补给
            var gate = road.FindAll(n => n.Depth >= Boss.Depth * 0.45f && n.Depth < Boss.Depth - 1);
            if (gate.Count > 0) { Node g = gate[Random.Range(0, gate.Count)]; g.Type = RoomType.EliteArena; g.Flame = true; road.Remove(g); }
            for (int i = 0; i < (big ? 2 : 1); i++) Put(RoomType.EliteArena, side, ends);
            // 商店和铁砧靠近中段，走到时手里已经有点钱
            side.Sort((a, b) => Mathf.Abs(a.Depth - 4).CompareTo(Mathf.Abs(b.Depth - 4)));
            Put(RoomType.ShopEmporium, side, ends);
            ends.Reverse();
            Put(RoomType.ForgeAnvil, ends, side);
            for (int i = 0; i < (big ? 3 : 2); i++) Put(RoomType.MysteryShrine, ends, side);
            // 营地：一间在主路中段，走累了正好歇；大层在岔路里再放一间
            var rest = road.FindAll(n => n.Type == RoomType.Combat && n.Depth >= Boss.Depth * 0.25f && n.Depth <= Boss.Depth * 0.7f);
            if (rest.Count > 0) { Node n = rest[Random.Range(0, rest.Count)]; n.Type = RoomType.Camp; road.Remove(n); } else Put(RoomType.Camp, side, ends);
            if (big) Put(RoomType.Camp, side, ends);
            // 书阁：每层一张残页，大层两张
            for (int i = 0; i < (big ? 2 : 1); i++) Put(RoomType.Archive, side, ends);
        }

        private static void Mix<T>(List<T> l)
        {
            for (int i = l.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (l[i], l[j]) = (l[j], l[i]); }
        }
    }
}
