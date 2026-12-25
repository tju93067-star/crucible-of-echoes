using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    public enum InteractableKind
    {
        TreasureChest,
        WeaponDrop,
        RelicDrop,
        ShopStall,
        ShopkeeperNpc,    // 万宝掌柜互动对话 + 10铸币盲盒博弈 + 店规震慑
        MysteryShrine,
        ForgeAnvil,
        SupplyPickup,
        FlipWorkbench,
        Camper,
        OldPage,          // 残页：读一读，点亮图鉴
        ChamberPortal,
        SecretFloorHatch,
        SpiritFlame       // 器灵之火：三选一炉印
    }

    public enum SupplySubType
    {
        HalfHeart,
        FullHeart,
        ArmorPlate,
        AstralKey,
        AmmoBox,
        MasterSeal,
        CrucibleJunk
    }

    /// <summary>
    /// 地牢房间内全部高精度可交互实体：
    /// 包括五阶宝箱、丝绒展台掉落物、带底座与标牌的行商货架、【墨商·万宝掌柜】互动NPC（含对话气泡、盲盒抽奖、店内开火发怒彩蛋）、
    /// 十种命运神龛、重铸铁砧、可掀翻战术掩体木桌与跨层传送阵。
    /// </summary>
    public class InteractableProp : MonoBehaviour
    {
        public InteractableKind Kind;
        public RoomController OwnerRoom;
        public RarityTier Tier;
        public bool IsLocked = true;
        public bool IsOpened;
        public bool IsMimic;
        public int ShardPrice;
        public List<MarkDefinition> Offer; // 这团火里的三枚炉印，第一次打开时定下来
        public int Rerolls;

        public WeaponDefinition HeldWeapon;
        public RelicDefinition HeldRelic;
        public ShrineType ShrineKind;
        public SupplySubType SupplyKind;

        public bool TableFlipped;
        public float PropHp = 45f;

        // 万宝掌柜专属状态
        public bool ShopkeeperAngry;
        private ActorRig _rig;
        private int _shopWarningShots;
        private int _dialogueStep;
        private bool _grabBagUsed;
        private float _npcAnimTimer;
        private int _npcAnimFrame;
        private float _bubbleResetTimer;

        private SpriteRenderer _sr;
        private GameObject _promptRoot;
        private TextMesh _labelMesh;
        private SpriteRenderer _promptPlateSr;
        private float _bobSeed;
        private GameObject _promptText;
        private IconStrip _strip;
        private bool _speechForced;

        /// <summary>同一句提示的图标版：按 E，要付什么，得到什么。</summary>
        private string PromptSpec()
        {
            switch (Kind)
            {
                case InteractableKind.ShopStall: return $"key_e coin{ShardPrice}";
                case InteractableKind.ForgeAnvil: return $"key_e coin{ShardPrice} arrow gun+25%";
                case InteractableKind.TreasureChest: return IsLocked ? "key_e key1" : "key_e";
                case InteractableKind.SecretFloorHatch: return "key_e key1";
                case InteractableKind.Camper: { Camp c = GetComponent<Camp>(); return c != null && !c.Given ? Camp.IconsOf(c.Hero) : "key_e"; }
                case InteractableKind.OldPage: return IsOpened ? "key_e" : "key_e book";
                case InteractableKind.ShopkeeperNpc: return _grabBagUsed ? "key_e" : $"key_e coin{ShardPrice} arrow dice";
                case InteractableKind.MysteryShrine:
                    return ShrineKind switch
                    {
                        ShrineType.BloodPact => "key_e heart_full-1 arrow gun",
                        ShrineType.DiceOfFate => "key_e arrow dice",
                        ShrineType.SerenitySpring => "key_e arrow heart_full+2 curse-3",
                        ShrineType.GlassCannon => "key_e heart_empty-1 arrow atk+55% armor+2",
                        ShrineType.ChallengeTrial => "key_e elite arrow chest",
                        ShrineType.Keymaster => "key_e curse+1 arrow key+3",
                        ShrineType.CompanionAltar => "key_e arrow spirit",
                        ShrineType.BlankEcho => "key_e arrow echo+5",
                        ShrineType.AmmoReforge => "key_e arrow gun+25% ammo",
                        _ => "key_e curse+2 arrow atk+30% coin+35"
                    };
                default: return "key_e";
            }
        }

        private void RefreshPromptMode()
        {
            bool text = ScreenText.On || (_speechForced && _bubbleResetTimer > 0f);
            if (_promptText.activeSelf != text) _promptText.SetActive(text);
            if (!text && _strip == null) _strip = IconStrip.Create(_promptRoot.transform, Vector3.zero, PromptSpec());
            if (_strip != null && _strip.gameObject.activeSelf == text) _strip.gameObject.SetActive(!text);
            if (!text) _strip.Set(PromptSpec());
        }

        private static readonly string[] ShopkeeperTips =
        {
            "「嘿嘿，按【空格/右键】翻滚留下的残影，能把敌人的子弹吸成你自己的追踪飞刃！」",
            "「听掌柜一句劝：每层都有一间裂纹暗墙密室，贴墙按【X键】引爆残影就能轰开发大财！」",
            "「没灵钥开箱？结结实实打它四下，箱子就散了，能捡块【概念炉渣】，加4%伤害哩！里头的好东西可就没喽。」",
            "「能不挨一下就宰掉关底首领的狠人，母炉都会赐一枚【无伤镇魂勋章】加生命上限！」"
        };

        public static InteractableProp CreateChest(RoomController room, Vector3 pos, RarityTier tier, bool locked, bool allowMimic)
        {
            pos = room.Ground(pos);
            GameObject go = new GameObject($"Chest_{tier}");
            go.transform.SetParent(room.transform);
            go.transform.position = pos;
            RoomDecor.Shadow(go.transform, (Vector2)pos + new Vector2(0f, -0.5f), 1.3f);

            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = InteractableKind.TreasureChest;
            p.Tier = tier;
            p.IsLocked = locked;

            int curse = GameManager.Instance != null ? GameManager.Instance.EntropyCurse : 0;
            p.IsMimic = allowMimic && Random.value < (0.07f + curse * 0.035f);

            p.InitVisual(PixelArtFactory.GetChestSprite(tier, false),
                locked ? $"{LoreAndClassesDatabase.GetRarityNameCn(tier)}宝箱  [E] 耗1灵钥开启" : $"{LoreAndClassesDatabase.GetRarityNameCn(tier)}宝箱  [E] 免费开启",
                PixelArtFactory.GetRarityColor(tier));
            return p;
        }

        public static InteractableProp CreateWeaponDrop(RoomController room, Vector3 pos, WeaponDefinition wpn)
        {
            pos = room.Ground(pos);
            GameObject go = new GameObject($"DropWpn_{wpn.NameCn}");
            go.transform.SetParent(room.transform);
            go.transform.position = pos;
            SpawnGroundShadow(go.transform, new Vector3(0f, -0.35f, 0f), 1.0f);

            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = InteractableKind.WeaponDrop;
            p.HeldWeapon = wpn;
            p.Tier = wpn.Rarity;
            p.InitVisual(PixelArtFactory.GetWeaponSprite(wpn),
                $"【{wpn.NameCn}】({LoreAndClassesDatabase.GetRarityNameCn(wpn.Rarity)})  [E] 拾取",
                PixelArtFactory.GetRarityColor(wpn.Rarity));
            return p;
        }

        public static InteractableProp CreateRelicDrop(RoomController room, Vector3 pos, RelicDefinition relic)
        {
            pos = room.Ground(pos);
            GameObject go = new GameObject($"DropRelic_{relic.NameCn}");
            go.transform.SetParent(room.transform);
            go.transform.position = pos;
            SpawnGroundShadow(go.transform, new Vector3(0f, -0.35f, 0f), 0.9f);

            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = InteractableKind.RelicDrop;
            p.HeldRelic = relic;
            p.Tier = relic.Rarity;
            Sprite icon = PixelArtFactory.GetRelicSprite(relic);
            go.transform.localScale = Vector3.one * 1.1f;
            p.InitVisual(icon,
                $"{(relic.IsActive ? "[法器]" : "[饰品]")} {relic.NameCn}  [E] 拾取",
                PixelArtFactory.GetRarityColor(relic.Rarity));
            return p;
        }

        public static InteractableProp CreateSupply(RoomController room, Vector3 pos, SupplySubType sub)
        {
            pos = room.Ground(pos);
            GameObject go = new GameObject($"Supply_{sub}");
            go.transform.SetParent(room.transform);
            go.transform.position = pos;
            SpawnGroundShadow(go.transform, new Vector3(0f, -0.28f, 0f), 0.8f);

            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = InteractableKind.SupplyPickup;
            p.SupplyKind = sub;

            (Sprite spr, Color col, string label) = sub switch
            {
                SupplySubType.HalfHeart => (PixelArtFactory.GetHudIconSprite("heart_half"), new Color(1f, 0.36f, 0.46f), "半颗赤心 (+0.5心) [E]"),
                SupplySubType.FullHeart => (PixelArtFactory.GetHudIconSprite("heart_full"), new Color(1f, 0.24f, 0.36f), "完整赤心 (+1心) [E]"),
                SupplySubType.ArmorPlate => (PixelArtFactory.GetHudIconSprite("armor"), new Color(0.38f, 0.88f, 1f), "超导护甲片 (+1甲) [E]"),
                SupplySubType.AstralKey => (PixelArtFactory.GetHudIconSprite("key"), new Color(1f, 0.86f, 0.28f), "星铸灵钥 (+1钥) [E]"),
                SupplySubType.AmmoBox => (ShotArt.Get("ammo")[0], new Color(0.38f, 0.96f, 0.48f), "万象弹药箱 (当前武器补一半备弹) [E]"),
                SupplySubType.MasterSeal => (ShotArt.Get("seal")[0], new Color(1f, 0.84f, 0.26f), "★ 无伤镇魂勋章 (+1心上限) [E]"),
                _ => (ShotArt.Get("slag")[0], new Color(0.85f, 0.75f, 0.58f), "概念炉渣 (+4%永久伤害) [E]")
            };

            go.transform.localScale = Vector3.one * 1.25f;
            p.InitVisual(spr, label, col);
            return p;
        }

        public static InteractableProp CreateShopStall(RoomController room, Vector3 pos, int basePrice, SupplySubType? supply, WeaponDefinition wpn, RelicDefinition relic)
        {
            // 丝绒石座展台垫底
            GameObject pedGo = new GameObject("VelvetPedestal");
            pedGo.transform.SetParent(room.transform);
            pedGo.transform.position = pos + new Vector3(0f, -0.34f, 0f);
            var pedSr = pedGo.AddComponent<SpriteRenderer>();
            pedSr.sprite = ShotArt.Get("stall")[0];
            pedSr.sortingOrder = SortingOrders.Prop - 1;

            GameObject go = new GameObject("ShopStallItem");
            go.transform.SetParent(room.transform);
            go.transform.position = pos + new Vector3(0f, 0.08f, 0f);
            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = InteractableKind.ShopStall;

            float discount = (PlayerController.Instance != null && PlayerController.Instance.ClassDef.Id == 3) ? 0.85f : 1f;
            if (Vows.On(Vow.Dear)) discount *= 2f;
            p.ShardPrice = Mathf.Max(5, Mathf.RoundToInt(basePrice * discount * (room != null ? Balance.Price(room.Chamber) : 1f)));

            if (wpn != null)
            {
                p.HeldWeapon = wpn;
                p.InitVisual(PixelArtFactory.GetWeaponSprite(wpn), $"{p.ShardPrice}铸币 · 【{wpn.NameCn}】 [E]购买", new Color(1f, 0.88f, 0.34f), true);
            }
            else if (relic != null)
            {
                p.HeldRelic = relic;
                go.transform.localScale = Vector3.one * 1.05f;
                p.InitVisual(PixelArtFactory.GetRelicSprite(relic),
                    $"{p.ShardPrice}铸币 · {relic.NameCn} [E]购买", new Color(1f, 0.88f, 0.34f), true);
            }
            else if (supply.HasValue)
            {
                p.SupplyKind = supply.Value;
                (Sprite icon, string sName) = supply.Value switch
                {
                    SupplySubType.FullHeart => (PixelArtFactory.GetHudIconSprite("heart_full"), "完整赤心"),
                    SupplySubType.ArmorPlate => (PixelArtFactory.GetHudIconSprite("armor"), "超导护甲"),
                    SupplySubType.AstralKey => (PixelArtFactory.GetHudIconSprite("key"), "星铸灵钥"),
                    _ => (ShotArt.Get("ammo")[0], "万象弹药箱")
                };
                go.transform.localScale = Vector3.one * 1.25f;
                p.InitVisual(icon, $"{p.ShardPrice}铸币 · {sName} [E]", new Color(1f, 0.90f, 0.38f), true);
            }

            // 摊位常驻小型价格木牌
            GameObject tagGo = new GameObject("PriceTag");
            tagGo.transform.SetParent(pedGo.transform);
            tagGo.transform.localPosition = new Vector3(0f, -0.45f, 0f);
            tagGo.transform.localScale = Vector3.one * 0.055f;
            TextMesh tm = tagGo.AddComponent<TextMesh>();
            tm.font = CrucibleUIBuilder.GetFont();
            tm.text = $"${p.ShardPrice}";
            tm.fontSize = 36;
            tm.fontStyle = FontStyle.Bold;
            tm.characterSize = 0.25f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(1f, 0.86f, 0.28f);
            tm.text = p.ShardPrice.ToString();
            WorldText.Fit(tm, 0.32f);
            MeshRenderer mr = tagGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = tm.font.material;
                mr.sortingOrder = SortingOrders.Prop + 2;
            }
            p._priceTagObj = tagGo;
            p._priceTagMesh = tm;
            return p;
        }

        private GameObject _priceTagObj;
        private TextMesh _priceTagMesh;

        public static InteractableProp CreateShopkeeperNpc(RoomController room, Vector3 pos)
        {
            GameObject go = new GameObject("NPC_Shopkeeper_Wanbao");
            go.transform.SetParent(room.transform);
            go.transform.position = pos;
            SpawnGroundShadow(go.transform, new Vector3(0f, -0.62f, 0f), 1.4f);

            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = InteractableKind.ShopkeeperNpc;
            p.ShardPrice = 12;
            p.InitVisual(PixelArtFactory.GetShopkeeperSprite(0, false),
                "墨商·万宝掌柜  [E] 攀谈 / 12铸币抽万宝盲盒",
                new Color(1f, 0.88f, 0.36f));
            p._sr.sortingOrder = SortingOrders.ActorBase;
            p._rig = ActorRig.Create(go.transform, "npc_merchant", SortingOrders.ActorBase);
            if (p._rig != null) p._sr.enabled = false;
            return p;
        }

        /// <summary>营地里歇脚的人。样子和说的话在 Camp 里。</summary>
        public static InteractableProp CreateCamper(RoomController room, Vector3 pos, int hero, string gift)
        {
            var go = new GameObject("Camper_" + hero);
            go.transform.SetParent(room.transform);
            go.transform.position = pos;
            SpawnGroundShadow(go.transform, new Vector3(0f, -0.5f, 0f), 1.1f);
            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = InteractableKind.Camper;
            string name = CharacterStories.Find("hero_" + hero)?.Name ?? "";
            p.InitVisual(null, $"{name}  [E] {gift}", new Color(1f, 0.86f, 0.55f));
            p._sr.enabled = false;
            p._promptRoot.transform.localPosition = new Vector3(0f, -0.95f, 0f); // 头顶要留给对话
            return p;
        }

        /// <summary>书阁里摊开的残页。</summary>
        public static InteractableProp CreateOldPage(RoomController room, Vector3 pos, int page)
        {
            var go = new GameObject("OldPage_" + page);
            go.transform.SetParent(room.transform);
            go.transform.position = pos;
            RoomDecor.Shadow(go.transform, (Vector2)pos + new Vector2(0f, -0.72f), 1.2f);
            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = InteractableKind.OldPage;
            p._page = page;
            p.InitVisual(ShotArt.Get("lectern")[0], "残页  [E] 读一读", new Color(1f, 0.90f, 0.62f));
            p._glow = AtmosphereController.CreateCarried(go.transform, 4.4f);
            p._glow.transform.position = pos + Vector3.up * 0.6f;
            p._glow.color = new Color(1f, 0.84f, 0.52f);
            p._glow.intensity = 1.05f;
            return p;
        }

        private int _page;
        private UnityEngine.Rendering.Universal.Light2D _glow;

        /// <summary>读残页：头一回会点亮这一页，再加背面画着的两样。</summary>
        private void ReadPage()
        {
            var found = new System.Collections.Generic.List<(Shelf, int)>();
            if (!IsOpened)
            {
                IsOpened = true;
                Codex.Light(Shelf.Page, _page);
                found = Codex.Reveal(OwnerRoom.Chamber, 2, transform.position);
                if (_glow != null) _glow.intensity *= 0.45f;
            }
            NotePage.Instance?.Open(_page, found);
        }

        public static InteractableProp CreateShrine(RoomController room, Vector3 pos, ShrineType type)
        {
            GameObject go = new GameObject($"Shrine_{type}");
            go.transform.SetParent(room.transform);
            go.transform.position = pos;
            RoomDecor.Shadow(go.transform, (Vector2)pos + new Vector2(0f, -0.96f), 1.9f);

            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = InteractableKind.MysteryShrine;
            p.ShrineKind = type;
            string look = "shrine" + (int)type;
            p.InitVisual(ShotArt.Get(look)[0], $"{GetShrineTitleCn(type)}  [E] 祈愿", new Color(0.45f, 0.95f, 1f));
            SpriteLoop.Play(p._sr, look);
            AtmosphereController.AddFire(go.transform, pos + Vector3.up * 0.5f, new Color(0.86f, 0.86f, 1f), 3.2f, 0.55f);
            return p;
        }

        public static InteractableProp CreateForgeAnvil(RoomController room, Vector3 pos, int price)
        {
            GameObject go = new GameObject("ForgeAnvil");
            go.transform.SetParent(room.transform);
            go.transform.position = pos;
            RoomDecor.Shadow(go.transform, (Vector2)pos + new Vector2(0f, -0.7f), 1.3f);

            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = InteractableKind.ForgeAnvil;
            p.ShardPrice = price;
            p.InitVisual(ShotArt.Get("anvil")[0], $"司炉重铸神砧  [E] {price}铸币淬炼主武器+25%", new Color(1f, 0.72f, 0.28f));
            SpriteLoop.Play(p._sr, "anvil");
            AtmosphereController.AddFire(go.transform, pos + Vector3.up * 0.5f, new Color(1f, 0.62f, 0.3f), 3.2f, 0.7f);
            return p;
        }

        public static InteractableProp CreateWorkbench(RoomController room, Vector3 pos)
        {
            GameObject go = new GameObject("FlipWorkbench");
            go.transform.SetParent(room.transform);
            go.transform.position = pos;
            RoomDecor.Shadow(go.transform, (Vector2)pos + new Vector2(0f, -0.46f), 1.5f);

            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = InteractableKind.FlipWorkbench;
            p.PropHp = 50f;
            p.InitVisual(ShotArt.Get("table")[0], "[E] 掀桌立起战术掩体", new Color(0.92f, 0.85f, 0.72f));
            return p;
        }

        /// <summary>器灵之火：小炉子里一团青紫色的火，碰一下就能选炉印。</summary>
        public static InteractableProp CreateSpiritFlame(RoomController room, Vector3 pos)
        {
            pos = room.Ground(pos);
            GameObject go = new GameObject("SpiritFlame");
            go.transform.SetParent(room.transform);
            go.transform.position = pos;
            SpawnGroundShadow(go.transform, new Vector3(0f, -0.42f, 0f), 1.1f);
            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = InteractableKind.SpiritFlame;
            p.InitVisual(ShotArt.Get("kiln")[0], "【器灵之火】 [E] 选一枚炉印", new Color(0.62f, 0.88f, 1f));
            SpriteLoop.Play(p._sr, "kiln", 9f);
            AtmosphereController.AddFire(go.transform, pos + Vector3.up * 0.4f, new Color(0.45f, 0.78f, 1f), 4.2f, 1.1f);
            VfxManager.Instance?.SpawnShockwave(pos, 0.2f, 2.2f, new Color(0.45f, 0.85f, 1f), 0.4f, 0.12f);
            return p;
        }

        /// <summary>选好了：火苗窜起来，散成火星，炉子熄掉。</summary>
        public void MarkTaken()
        {
            Vector2 at = transform.position;
            ParticleField.Sparks(at + Vector2.up * 0.5f, Vector2.up, 34, 55f, 8f, new Color(0.5f, 0.9f, 1f), 0.09f, 0.6f);
            VfxManager.Instance?.SpawnShockwave(at, 0.2f, 3.2f, new Color(0.5f, 0.88f, 1f), 0.36f, 0.14f);
            AtmosphereController.Flash(at, new Color(0.6f, 0.9f, 1f), 5f, 1.8f, 0.35f);
            PlayerController.Instance?.Rig?.White(0.12f);
            CameraRig2D.Instance?.AddShake(0.12f);
            ConsumeSelf();
        }

        public static InteractableProp CreatePortal(RoomController room, Vector3 pos, bool secretHatch)
        {
            GameObject go = new GameObject(secretHatch ? "SecretHatch" : "ChamberPortal");
            go.transform.SetParent(room.transform);
            go.transform.position = pos;
            var p = go.AddComponent<InteractableProp>();
            p.OwnerRoom = room;
            p.Kind = secretHatch ? InteractableKind.SecretFloorHatch : InteractableKind.ChamberPortal;
            p.InitVisual(ShotArt.Get(secretHatch ? "hatch" : "portal")[0],
                secretHatch ? "【隐秘暗层裂隙】 [E] 耗1灵钥潜入未知秘境" : "【深渊跃迁阵】 [E] 前往下一层回廊",
                secretHatch ? new Color(1f, 0.50f, 0.96f) : new Color(0.38f, 0.92f, 1f));
            SpriteLoop.Play(p._sr, secretHatch ? "hatch" : "portal", 9f);
            p._sr.sortingOrder = SortingOrders.Puddle + 2; // 贴地，人站在上面
            AtmosphereController.AddFire(go.transform, pos, secretHatch ? new Color(0.8f, 0.55f, 1f) : new Color(0.45f, 0.85f, 1f), 3.6f, 0.8f);
            return p;
        }

        private static void SpawnGroundShadow(Transform parent, Vector3 localOffset, float scale)
        {
            GameObject sh = new GameObject("Shadow");
            sh.transform.SetParent(parent);
            sh.transform.localPosition = localOffset;
            sh.transform.localScale = Vector3.one * scale;
            var sr = sh.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArtFactory.GetShadowOvalSprite();
            sr.sortingOrder = SortingOrders.Shadow;
        }

        private void InitVisual(Sprite sprite, string prompt, Color labelColor, bool shopItem = false)
        {
            _bobSeed = Random.Range(0f, 10f);
            _sr = gameObject.AddComponent<SpriteRenderer>();
            _sr.sprite = sprite;
            _sr.sortingOrder = SortingOrders.Prop + (shopItem ? 1 : 0);

            _promptRoot = new GameObject("PromptBadge");
            _promptRoot.transform.SetParent(transform);
            _promptRoot.transform.localPosition = new Vector3(0f, Kind == InteractableKind.ShopkeeperNpc ? 1.25f : 0.98f, 0f);

            // 深色半透明鎏金底板衬托文字，彻底解决裸字难读问题！
            _promptText = new GameObject("Text");
            _promptText.transform.SetParent(_promptRoot.transform, false);
            GameObject plate = new GameObject("Plate");
            plate.transform.SetParent(_promptText.transform);
            plate.transform.localPosition = Vector3.zero;
            _promptPlateSr = plate.AddComponent<SpriteRenderer>();
            _promptPlateSr.sprite = PixelArtFactory.GetWhitePixel();
            _promptPlateSr.color = new Color(0.05f, 0.04f, 0.09f, 0.88f);
            _promptPlateSr.sortingOrder = SortingOrders.FloatingText - 3;
            plate.transform.localScale = new Vector3(Mathf.Clamp(prompt.Length * 0.23f + 0.6f, 2.2f, 7.6f), 0.56f, 1f);

            GameObject lblGo = new GameObject("Label");
            lblGo.transform.SetParent(_promptText.transform);
            lblGo.transform.localPosition = Vector3.zero;
            lblGo.transform.localScale = Vector3.one * 0.062f;
            _labelMesh = lblGo.AddComponent<TextMesh>();
            _labelMesh.font = CrucibleUIBuilder.GetFont();
            _labelMesh.text = prompt;
            _labelMesh.fontSize = 36;
            _labelMesh.fontStyle = FontStyle.Bold;
            _labelMesh.characterSize = 0.25f;
            _labelMesh.anchor = TextAnchor.MiddleCenter;
            _labelMesh.color = labelColor;
            WorldText.Fit(_labelMesh, 0.27f, _promptPlateSr);

            MeshRenderer mr = lblGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = _labelMesh.font.material;
                mr.sortingOrder = SortingOrders.FloatingText - 1;
            }
            _promptRoot.SetActive(false);
        }

        public void SetOverheadSpeech(string line, Color col, float holdSeconds = 3.5f, bool asked = false)
        {
            if (_labelMesh == null || _promptPlateSr == null) return;
            if (!ScreenText.On && !asked) return; // 没找掌柜说话，就不自己冒字
            _speechForced = asked;
            _labelMesh.text = line;
            _labelMesh.color = col;
            WorldText.Fit(_labelMesh, 0.27f, _promptPlateSr);
            _bubbleResetTimer = holdSeconds;
            _promptRoot.SetActive(true);
            RefreshPromptMode();
        }

        public void NotifyGunfireInShop()
        {
            if (Kind != InteractableKind.ShopkeeperNpc) return;
            _shopWarningShots++;
            _rig?.Hop(2.6f); // 吓一跳
            if (_shopWarningShots == 1)
            {
                SetOverheadSpeech("「喂！小本买卖，休在万宝铺里乱开铳！」", new Color(1f, 0.78f, 0.28f), 3.2f);
            }
            else if (_shopWarningShots == 2)
            {
                ShopkeeperAngry = true;
                _sr.sprite = PixelArtFactory.GetShopkeeperSprite(_npcAnimFrame, true);
                SetOverheadSpeech("「再敢开一枪，本掌柜全场涨价五成并请你吃金算盘！」", new Color(1f, 0.35f, 0.35f), 3.5f);
            }
            else if (_shopWarningShots == 3)
            {
                ShopkeeperAngry = true;
                SetOverheadSpeech("「敬酒不吃吃罚酒！接我万宝金珠阵，全场涨价50%！」", new Color(1f, 0.22f, 0.28f), 4.5f);
                ProceduralAudioManager.Instance?.PlaySfx("boss_roar", 0.75f, 1.25f);
                OwnerRoom?.HikeAllShopPrices(1.5f);
                // 发射一圈金色算盘珠弹幕警告震慑！
                for (int i = 0; i < 14; i++)
                {
                    float r = (i * (360f / 14f)) * Mathf.Deg2Rad;
                    ProjectileManager.Instance?.SpawnEnemyProjectile(transform.position, new Vector2(Mathf.Cos(r), Mathf.Sin(r)), 7.8f, new Color(1f, 0.82f, 0.2f));
                }
            }
        }

        public void MultiplyShopPrice(float factor)
        {
            if (Kind != InteractableKind.ShopStall || IsOpened) return;
            ShardPrice = Mathf.RoundToInt(ShardPrice * factor);
            if (_priceTagMesh != null)
            {
                _priceTagMesh.text = ShardPrice.ToString();
                _priceTagMesh.color = new Color(1f, 0.36f, 0.36f);
            }
        }

        private Vector3 _tossFrom, _tossTo, _tossShade;
        private float _toss = -1f;

        /// <summary>正从箱子里飞出来，落地前捡不到。</summary>
        public bool Flying => _toss >= 0f;

        /// <summary>从箱口抛出来，落在原来的位置上。</summary>
        private InteractableProp Toss(Vector3 from, float delay)
        {
            _tossFrom = from;
            _tossTo = transform.position;
            _toss = 0f;
            _tossDelay = delay;
            if (transform.childCount > 0) _tossShade = transform.GetChild(0).localPosition;
            _promptRoot.SetActive(false);
            _sr.enabled = false;
            return this;
        }

        private float _tossDelay;

        private void TickToss()
        {
            if ((_tossDelay -= Time.deltaTime) > 0f) return;
            _sr.enabled = true;
            _toss += Time.deltaTime / 0.46f;
            float u = Mathf.Min(1f, _toss), h = 4f * u * (1f - u) * 1.35f;
            transform.position = Vector3.Lerp(_tossFrom, _tossTo, u) + Vector3.up * h;
            transform.rotation = Quaternion.Euler(0f, 0f, (1f - u) * (_tossTo.x < _tossFrom.x ? 300f : -300f));
            if (transform.childCount > 0) transform.GetChild(0).localPosition = Quaternion.Inverse(transform.rotation) * (_tossShade + Vector3.down * h / Mathf.Max(0.1f, transform.localScale.y));
            if (u < 1f) return;
            _toss = -1f;
            transform.SetPositionAndRotation(_tossTo, Quaternion.identity);
            if (transform.childCount > 0) transform.GetChild(0).localPosition = _tossShade;
            Color c = PixelArtFactory.GetRarityColor(Tier);
            ParticleField.Dust(_tossTo + Vector3.down * 0.35f, Vector2.up, 7, 180f, 2.2f, new Color(0.6f, 0.55f, 0.55f, 0.8f), 0.14f);
            ParticleField.Sparks(_tossTo, Vector2.up, 6 + (int)Tier * 4, 180f, 5f, c, 0.06f, 0.35f);
            VfxManager.Instance?.SpawnShockwave(_tossTo, 0.15f, 0.9f + (int)Tier * 0.25f, c, 0.28f, 0.08f);
            ProceduralAudioManager.Instance?.PlaySfx("mat_W", 0.5f, 1.15f);
        }

        /// <summary>开箱：先抖，箱缝漏光；越稀有抖得越久、漏得越亮；然后弹开，东西抛出来。</summary>
        private System.Collections.IEnumerator Burst()
        {
            Color c = PixelArtFactory.GetRarityColor(Tier);
            Vector3 home = _home ?? transform.position, size = transform.localScale;
            float charge = 0.30f + (int)Tier * 0.09f, spark = 0f;
            ProceduralAudioManager.Instance?.PlaySfx("chest_rattle", 0.8f, 1f + (int)Tier * 0.04f);
            for (float t = 0f; t < charge; t += Time.deltaTime)
            {
                float k = t / charge;
                transform.position = home + new Vector3(Mathf.Sin(t * 74f) * 0.035f * (0.4f + k), Mathf.Abs(Mathf.Sin(t * 37f)) * 0.05f * k, 0f);
                transform.localScale = new Vector3(size.x * (1f + 0.07f * k), size.y * (1f - 0.09f * k), size.z);
                if ((spark -= Time.deltaTime) <= 0f)
                {
                    spark = 0.05f;
                    ParticleField.Sparks(home + new Vector3(Random.Range(-0.42f, 0.42f), 0.02f, 0f), Vector2.up, 1 + (int)Tier / 2, 26f, 3f + 3f * k, c, 0.055f, 0.3f);
                }
                yield return null;
            }
            if (_crack != null) Destroy(_crack.gameObject);
            _sr.sprite = PixelArtFactory.GetChestSprite(Tier, true);
            ProceduralAudioManager.Instance?.PlaySfx("chest_open", 0.9f, 1f - (int)Tier * 0.02f);
            VfxManager.Instance?.SpawnShockwave(home, 0.2f, 2.2f + (int)Tier * 0.4f, c, 0.3f);
            ParticleField.Sparks(home + Vector3.up * 0.15f, Vector2.up, 14 + (int)Tier * 9, 65f, 8f + (int)Tier, c, 0.08f, 0.5f);
            AtmosphereController.Flash(home, Color.Lerp(c, Color.white, 0.35f), 3.5f + (int)Tier, 1.3f, 0.35f);
            if ((int)Tier >= 3) { GameFeel.HitStop(0.05f); CameraRig2D.Instance?.AddShake(0.12f); }
            Drop(home + Vector3.up * 0.25f);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                float q = Mathf.Sin(t / 0.3f * Mathf.PI * 2f) * Mathf.Exp(-t * 9f) * 0.22f;
                transform.position = home;
                transform.localScale = new Vector3(size.x * (1f - q * 0.7f), size.y * (1f + q), size.z);
                yield return null;
            }
            transform.localScale = size;
        }

        private void Update()
        {
            if (_toss >= 0f) { TickToss(); return; }
            if (PlayerController.Instance == null || _promptRoot == null) return;

            if (Kind == InteractableKind.ShopkeeperNpc)
            {
                if (_rig != null)
                {
                    _rig.LookTarget = PlayerController.Instance.transform;
                    _rig.Angry = ShopkeeperAngry;
                    _rig.Talking = _bubbleResetTimer > 0f;
                }
                _npcAnimTimer += Time.deltaTime;
                if (_rig == null && _npcAnimTimer >= 0.4f)
                {
                    _npcAnimTimer = 0f;
                    _npcAnimFrame = 1 - _npcAnimFrame;
                    _sr.sprite = PixelArtFactory.GetShopkeeperSprite(_npcAnimFrame, ShopkeeperAngry);
                }
                if (_bubbleResetTimer > 0f)
                {
                    _bubbleResetTimer -= Time.deltaTime;
                    if (_bubbleResetTimer <= 0f)
                    {
                        string defPrompt = _grabBagUsed
                            ? "墨商·万宝掌柜  [E] 听取裂界秘闻"
                            : $"墨商·万宝掌柜  [E] 攀谈 / {ShardPrice}铸币抽万宝盲盒";
                        _labelMesh.text = defPrompt;
                        _labelMesh.color = new Color(1f, 0.88f, 0.36f);
                        WorldText.Fit(_labelMesh, 0.27f, _promptPlateSr);
                        RefreshPromptMode();
                    }
                    return;
                }
            }
            else if (Kind == InteractableKind.WeaponDrop || Kind == InteractableKind.RelicDrop || Kind == InteractableKind.ShopStall || Kind == InteractableKind.ChamberPortal || Kind == InteractableKind.SecretFloorHatch)
            {
                float hoverY = Mathf.Sin(Time.time * 3.2f + _bobSeed) * 0.05f;
                _sr.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 2.5f + _bobSeed) * 3.5f);
                _promptRoot.transform.rotation = Quaternion.identity;
                if (Kind == InteractableKind.ShopStall)
                    transform.localPosition = new Vector3(transform.localPosition.x, transform.localPosition.y + hoverY * Time.deltaTime, 0f);
            }

            if (HeldWeapon != null) PairHint();

            if (Kind == InteractableKind.SupplyPickup && !IsOpened && AutoPickup(PlayerController.Instance)) return;

            float triggerDist = Kind == InteractableKind.ShopkeeperNpc ? 2.8f : 1.95f;
            bool showPrompt = !IsOpened && !(Kind == InteractableKind.FlipWorkbench && TableFlipped) &&
                              Vector2.Distance(PlayerController.Instance.transform.position, transform.position) <= triggerDist;
            if (_promptRoot.activeSelf != showPrompt)
                _promptRoot.SetActive(showPrompt);
            if (showPrompt) RefreshPromptMode();
            if (_priceTagObj != null && _priceTagObj.activeSelf != ScreenText.On) _priceTagObj.SetActive(ScreenText.On);
        }

        private SpriteRenderer _star, _mateIcon;

        /// <summary>地上或货架上这把枪的搭档就在你背上：背后亮一颗星，旁边露出搭档的样子。</summary>
        private void PairHint()
        {
            int mate = GunPairs.Mate(HeldWeapon.Id);
            bool show = false;
            if (mate > 0 && !IsOpened) foreach (WeaponRuntimeInstance w in PlayerController.Instance.Arsenal) if (w.Def.Id == mate) { show = true; break; }
            if (_star == null)
            {
                if (!show) return;
                _star = new GameObject("PairStar").AddComponent<SpriteRenderer>();
                _star.transform.SetParent(transform, false);
                _star.sprite = Resources.Load<Sprite>("UI/clash_star");
                _star.sortingLayerID = _sr.sortingLayerID;
                _star.sortingOrder = _sr.sortingOrder - 1;
                _mateIcon = new GameObject("PairMate").AddComponent<SpriteRenderer>();
                _mateIcon.transform.SetParent(transform, false);
                _mateIcon.sprite = PixelArtFactory.GetWeaponSprite(WeaponCatalog.Get(mate));
                _mateIcon.sortingLayerID = _sr.sortingLayerID;
                _mateIcon.sortingOrder = _sr.sortingOrder + 1;
                if (AtmosphereController.Instance != null) _star.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
            }
            if (_star.enabled != show) _star.enabled = _mateIcon.enabled = show;
            if (!show) return;
            float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.time * 2.4f + _bobSeed)), 6f);
            _star.transform.localScale = Vector3.one * (1.12f + 0.14f * beat);
            _star.transform.rotation = Quaternion.Euler(0f, 0f, 6f * Mathf.Sin(Time.time * 1.3f));
            _mateIcon.transform.localPosition = new Vector3(0.66f, 0.62f + 0.04f * beat, 0f);
            _mateIcon.transform.localScale = Vector3.one * 0.52f;
            _mateIcon.transform.rotation = Quaternion.Euler(0f, 0f, 18f);
        }

        private float _age, _pull;

        /// <summary>走近了补给会自己飞过来，不用停下来按键；用不上的（满血的红心、弹药还多）留在地上。</summary>
        private bool AutoPickup(PlayerController p)
        {
            _age += Time.deltaTime;
            float bob = Mathf.Sin(Time.time * 3f + _bobSeed);
            _sr.transform.localRotation = Quaternion.Euler(0f, 0f, bob * 3f);
            _promptRoot.transform.rotation = Quaternion.identity;
            if (_age < 0.45f || !Wants(p, SupplyKind)) { _pull = 0f; return false; }
            Vector2 to = p.transform.position - transform.position;
            float d = to.magnitude;
            if (d > 2.4f && _pull <= 0f) return false;
            _pull = Mathf.Min(1f, _pull + Time.deltaTime * 3.2f);
            transform.position += (Vector3)(to.normalized * Mathf.Min(d, Mathf.Lerp(1.5f, 17f, _pull * _pull) * Time.deltaTime));
            if (d > 0.42f) return false;
            Interact(p);
            return true;
        }

        private static bool Wants(PlayerController p, SupplySubType kind)
        {
            switch (kind)
            {
                case SupplySubType.HalfHeart:
                case SupplySubType.FullHeart: return p.CurrentHalfHearts < p.MaxHalfHearts;
                case SupplySubType.AmmoBox: { var w = p.CurrentWeapon; return w != null && w.ReserveAmmo >= 0 && w.ReserveAmmo < w.Def.Reserve * 0.6f; }
                default: return true;
            }
        }

        public void Interact(PlayerController player)
        {
            if (IsOpened || player == null) return;

            switch (Kind)
            {
                case InteractableKind.ShopkeeperNpc:
                    InteractWithShopkeeper(player);
                    break;

                case InteractableKind.Camper:
                    GetComponent<Camp>()?.Help(player);
                    break;

                case InteractableKind.OldPage:
                    ReadPage();
                    break;

                case InteractableKind.FlipWorkbench:
                    if (!TableFlipped)
                    {
                        TableFlipped = true;
                        _sr.sprite = ShotArt.Get("table_f")[0];
                        ProjectileManager.Instance?.ClearEnemyProjectilesInRadius(transform.position, 1.8f);
                        VfxManager.Instance?.SpawnShockwave(transform.position, 0.2f, 1.8f, new Color(0.95f, 0.8f, 0.5f), 0.18f);
                        ProceduralAudioManager.Instance?.PlaySfx("hit_enemy", 0.7f, 0.8f);
                    }
                    break;

                case InteractableKind.TreasureChest:
                    OpenChest(player, false);
                    break;

                case InteractableKind.WeaponDrop:
                    player.AcquireWeapon(HeldWeapon);
                    PickupShow.Play(player, _sr.sprite, Tier);
                    ConsumeSelf();
                    break;

                case InteractableKind.RelicDrop:
                    player.AcquireRelic(HeldRelic);
                    PickupShow.Play(player, _sr.sprite, Tier);
                    ConsumeSelf();
                    break;

                case InteractableKind.SupplyPickup:
                    if (ApplySupply(player, SupplyKind))
                        ConsumeSelf();
                    break;

                case InteractableKind.ShopStall:
                    if (GameManager.Instance.CrucibleShards < ShardPrice)
                    {
                        VfxManager.Instance?.SpawnFloatingText(transform.position, "铸币不足!", Color.red, 1.0f, icon: "coin!");
                        OwnerRoom?.ShopkeeperSay("「客官囊中羞涩呀，再去清两间房攒点铸币吧！」", new Color(1f, 0.82f, 0.35f));
                        return;
                    }
                    if (HeldWeapon != null)
                    {
                        GameManager.Instance.SpendShards(ShardPrice);
                        player.AcquireWeapon(HeldWeapon);
                        PickupShow.Play(player, _sr.sprite, Tier);
                        OwnerRoom?.ShopkeeperSay("「好眼力！这把器灵可是老夫压箱底的宝贝！」", new Color(0.45f, 1f, 0.65f));
                        ConsumeSelf();
                    }
                    else if (HeldRelic != null)
                    {
                        GameManager.Instance.SpendShards(ShardPrice);
                        player.AcquireRelic(HeldRelic);
                        PickupShow.Play(player, _sr.sprite, Tier);
                        OwnerRoom?.ShopkeeperSay("「成交！戴上这件秘宝，关底那位也奈何不得你！」", new Color(0.45f, 1f, 0.65f));
                        ConsumeSelf();
                    }
                    else if (ApplySupply(player, SupplyKind))
                    {
                        GameManager.Instance.SpendShards(ShardPrice);
                        OwnerRoom?.ShopkeeperSay("「多谢惠顾！祝客官一路武运昌隆！」", new Color(0.45f, 1f, 0.65f));
                        ConsumeSelf();
                    }
                    break;

                case InteractableKind.ForgeAnvil:
                    if (GameManager.Instance.CrucibleShards < ShardPrice)
                    {
                        VfxManager.Instance?.SpawnFloatingText(transform.position, "铸币不足!", Color.red, 1.0f, icon: "coin!");
                        return;
                    }
                    GameManager.Instance.SpendShards(ShardPrice);
                    player.UpgradeCurrentWeaponAtAnvil();
                    IsOpened = true;
                    break;

                case InteractableKind.MysteryShrine:
                    ActivateShrine(player);
                    break;

                case InteractableKind.SpiritFlame:
                    MarkPicker.Instance?.Open(this);
                    break;

                case InteractableKind.ChamberPortal:
                    GameManager.Instance.AdvanceToNextChamber(false);
                    break;

                case InteractableKind.SecretFloorHatch:
                    if (GameManager.Instance.AstralKeys <= 0)
                    {
                        VfxManager.Instance?.SpawnFloatingText(transform.position, "需要1把星铸灵钥!", Color.yellow, 1.05f, icon: "key!");
                        return;
                    }
                    GameManager.Instance.AstralKeys--;
                    GameManager.Instance.AdvanceToNextChamber(true);
                    break;
            }
        }

        private void InteractWithShopkeeper(PlayerController player)
        {
            ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.65f, 1.1f);
            if (!_grabBagUsed && GameManager.Instance.CrucibleShards >= ShardPrice)
            {
                _grabBagUsed = true;
                GameManager.Instance.SpendShards(ShardPrice);
                float roll = Random.value;
                Vector3 dropPos = transform.position + new Vector3(0f, -2.5f, 0f);
                if (roll < 0.35f)
                {
                    OwnerRoom.RegisterDynamicProp(CreateWeaponDrop(OwnerRoom, dropPos, WeaponCatalog.RollByRarity(RarityTier.B_Jade, RarityTier.A_Crimson)));
                    SetOverheadSpeech("「哈哈！手气逆天！万宝盲盒开出上等神兵啦！」", new Color(1f, 0.88f, 0.28f), 4.0f, true);
                }
                else if (roll < 0.70f)
                {
                    OwnerRoom.RegisterDynamicProp(CreateRelicDrop(OwnerRoom, dropPos, RelicCatalog.RollRelic(RarityTier.B_Jade, RarityTier.A_Crimson)));
                    SetOverheadSpeech("「妙哉！盲盒开出一件翠玉绯金秘宝！」", new Color(0.45f, 1f, 0.72f), 4.0f, true);
                }
                else
                {
                    GameManager.Instance.AstralKeys += 1;
                    player.AddArmor(1);
                    SetOverheadSpeech("「盲盒开出【1把灵钥 + 1层超导护甲】，稳赚不赔！」", Color.cyan, 4.0f, true);
                }
                return;
            }

            string tip = ShopkeeperTips[_dialogueStep % ShopkeeperTips.Length];
            _dialogueStep++;
            SetOverheadSpeech(tip, new Color(1f, 0.92f, 0.65f), 4.2f, true);
        }

        public void OpenChest(PlayerController player, bool forcedFree)
        {
            if (IsOpened) return;
            if (IsMimic) { TriggerMimicAmbush(); return; }

            if (IsLocked && !forcedFree)
            {
                if (GameManager.Instance.AstralKeys <= 0)
                {
                    VfxManager.Instance?.SpawnFloatingText(transform.position, "需要灵钥! (或开火砸箱)", new Color(1f, 0.75f, 0.25f), 1.0f, icon: "key!");
                    return;
                }
                GameManager.Instance.AstralKeys--;
            }

            IsOpened = true;
            StartCoroutine(Burst());
            OwnerRoom?.SpringAmbush();
        }

        private void Drop(Vector3 mouth)
        {
            bool rainbowMiracle = Random.value < 0.025f;
            int drops = rainbowMiracle ? 3 : 1;
            if (rainbowMiracle)
                GameHUD.Instance?.ShowBanner("★ 奇迹虹光宝箱！连爆三件神兵秘宝！ ★", Color.magenta);

            for (int i = 0; i < drops; i++)
            {
                Vector3 offset = new Vector3((i - (drops - 1) * 0.5f) * 1.2f, -0.95f, 0f);
                var created = Random.value < 0.55f
                    ? CreateWeaponDrop(OwnerRoom, transform.position + offset, WeaponCatalog.RollByRarity(Tier, Tier))
                    : CreateRelicDrop(OwnerRoom, transform.position + offset, RelicCatalog.RollRelic(Tier, Tier));
                OwnerRoom?.RegisterDynamicProp(created.Toss(mouth, i * 0.09f));
            }
        }

        // ---------------------------------------------------------------- 砸箱子
        /// <summary>宝箱不看伤害，只数挨了几下：第四下就坏。</summary>
        public const int ChestHits = 4;
        private int _knocks;
        private float _knockAt = -1f;
        private SpriteRenderer _crack;
        public int Knocks => _knocks;

        /// <summary>挨一下。同一枪的几颗弹丸前后脚到，只算一下。</summary>
        public void KnockChest(Vector2 from)
        {
            if (IsOpened || Kind != InteractableKind.TreasureChest || Time.time - _knockAt < 0.14f) return;
            if (IsMimic) { TriggerMimicAmbush(); return; }
            _knockAt = Time.time;
            _knocks++;
            Vector2 at = transform.position, away = (at - from).sqrMagnitude > 0.001f ? (at - from).normalized : Vector2.up;
            Color wood = new Color(0.62f, 0.42f, 0.26f), dark = new Color(0.28f, 0.17f, 0.14f);
            if (_knocks < ChestHits)
            {
                if (_crack == null)
                {
                    _crack = new GameObject("Crack").AddComponent<SpriteRenderer>();
                    _crack.transform.SetParent(transform, false);
                    _crack.sortingOrder = _sr.sortingOrder + 1;
                }
                _crack.sprite = ShotArt.Get("chestk" + (_knocks - 1))[0];
                ParticleField.Chunks(at, away, 3 + _knocks * 2, 60f, 3.6f, wood, dark, 0.09f, 0.3f, 1.2f, 2.6f);
                ProceduralAudioManager.Instance?.PlaySfx("mat_W", 0.8f, 1.1f - _knocks * 0.1f);
                StartCoroutine(Flinch(away));
                return;
            }
            IsOpened = true;
            if (_crack != null) Destroy(_crack.gameObject);
            _sr.sprite = ShotArt.Get($"chest{(int)Tier}x")[0];
            _promptRoot.SetActive(false);
            ParticleField.Chunks(at, away, 20, 120f, 5f, wood, dark, 0.13f, 0.4f, 1.6f, 3.8f);
            ParticleField.Dust(at, away, 10, 180f, 2f, new Color(0.5f, 0.44f, 0.42f, 0.8f), 0.16f);
            CameraRig2D.Instance?.AddShake(0.16f);
            ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.5f, 1.3f);
            ProceduralAudioManager.Instance?.PlaySfx("mat_W", 0.9f, 0.7f);
            VfxManager.Instance?.SpawnFloatingText(at, "宝箱碎裂!", new Color(0.9f, 0.65f, 0.4f), 1.1f);

            float roll = Random.value;
            Vector3 down = transform.position + Vector3.down * 0.65f;
            InteractableProp drop = roll < 0.80f ? CreateSupply(OwnerRoom, down, SupplySubType.CrucibleJunk)
                : roll < 0.94f ? CreateSupply(OwnerRoom, down, Random.value < 0.5f ? SupplySubType.HalfHeart : SupplySubType.AstralKey)
                : CreateWeaponDrop(OwnerRoom, down, WeaponCatalog.RollByRarity(RarityTier.D_Ash, Tier));
            OwnerRoom?.RegisterDynamicProp(drop);
            OwnerRoom?.SpringAmbush();
        }

        private System.Collections.IEnumerator Flinch(Vector2 away)
        {
            Vector3 home = _home ??= transform.position;
            for (float t = 0f; t < 0.22f; t += Time.deltaTime)
            {
                float k = Mathf.Exp(-t * 14f);
                transform.position = home + (Vector3)(away * (0.10f * k)) + new Vector3(Mathf.Sin(t * 90f) * 0.04f * k, 0f, 0f);
                yield return null;
            }
            transform.position = home;
        }

        private Vector3? _home;

        public void DamageBreakableProp(float dmg)
        {
            if (IsOpened) return;
            if (Kind == InteractableKind.FlipWorkbench && TableFlipped)
            {
                PropHp -= dmg;
                if (PropHp <= 0f)
                {
                    VfxManager.Instance?.SpawnFloatingText(transform.position, "掩体粉碎!", new Color(0.85f, 0.75f, 0.55f), 0.9f);
                    Destroy(gameObject);
                }
            }
        }

        private void TriggerMimicAmbush()
        {
            IsOpened = true;
            VfxManager.Instance?.SpawnFloatingText(transform.position, "⚠ 拟态宝箱魔暴起！", new Color(1f, 0.25f, 0.35f), 1.25f, 1.2f);
            ProceduralAudioManager.Instance?.PlaySfx("boss_roar", 0.7f, 1.35f);

            var list = MonsterAndBossCatalog.GetMonstersForChamber(GameManager.Instance.CurrentChamber);
            MonsterDefinition mimicDef = list[9 % list.Count];
            EnemyController.Spawn(mimicDef, transform.position, OwnerRoom, true);
            var reward = Random.value < 0.55f
                ? CreateWeaponDrop(OwnerRoom, transform.position + Vector3.down * 0.85f, WeaponCatalog.RollByRarity(Tier, RarityTier.S_Mythic))
                : CreateRelicDrop(OwnerRoom, transform.position + Vector3.down * 0.85f, RelicCatalog.RollRelic(Tier, RarityTier.S_Mythic));
            OwnerRoom?.RegisterDynamicProp(reward);
            Destroy(gameObject);
        }

        private static bool ApplySupply(PlayerController player, SupplySubType sub)
        {
            switch (sub)
            {
                case SupplySubType.HalfHeart:
                    if (player.CurrentHalfHearts >= player.MaxHalfHearts)
                    {
                        VfxManager.Instance?.SpawnFloatingText(player.transform.position, "生命已满", Color.gray, 0.9f, icon: "heart_full!");
                        return false;
                    }
                    player.HealHalfHearts(1);
                    break;
                case SupplySubType.FullHeart:
                    if (player.CurrentHalfHearts >= player.MaxHalfHearts)
                    {
                        VfxManager.Instance?.SpawnFloatingText(player.transform.position, "生命已满", Color.gray, 0.9f, icon: "heart_full!");
                        return false;
                    }
                    player.HealHalfHearts(2);
                    break;
                case SupplySubType.ArmorPlate:
                    player.AddArmor(1);
                    break;
                case SupplySubType.AstralKey:
                    GameManager.Instance.AstralKeys++;
                    break;
                case SupplySubType.AmmoBox:
                    player.TopUpCurrentWeapon(Balance.BoxShare);
                    break;
                case SupplySubType.MasterSeal:
                    player.AddMaxHeartContainer(2, true);
                    GameHUD.Instance?.ShowBanner("★ 荣获【无伤镇魂勋章】！生命上限永久+1心 ★", new Color(1f, 0.85f, 0.25f));
                    break;
                case SupplySubType.CrucibleJunk:
                    player.JunkCount++;
                    VfxManager.Instance?.SpawnFloatingText(player.transform.position, $"概念炉渣 x{player.JunkCount} (伤害+4%!)", new Color(0.95f, 0.78f, 0.45f), 1.0f, icon: "atk");
                    break;
            }
            ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.75f);
            return true;
        }

        private void Pops(params string[] icons)
        {
            if (ScreenText.On) return;
            for (int i = 0; i < icons.Length; i++) VfxManager.Instance?.SpawnIconPop(transform.position + Vector3.up * 0.4f, icons[i], (i - (icons.Length - 1) * 0.5f) * 0.7f);
        }

        private void ActivateShrine(PlayerController p)
        {
            IsOpened = true;
            _sr.color = new Color(0.55f, 0.55f, 0.6f);
            ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.8f);

            switch (ShrineKind)
            {
                case ShrineType.BloodPact:
                    if (p.CurrentHalfHearts > 2)
                    {
                        p.CurrentHalfHearts -= 2;
                        OwnerRoom?.RegisterDynamicProp(CreateWeaponDrop(OwnerRoom, transform.position + Vector3.down * 1.1f, WeaponCatalog.RollByRarity(RarityTier.A_Crimson, RarityTier.S_Mythic)));
                        GameHUD.Instance?.ShowBanner("【血契神龛】献祭1颗赤心，换取绯金/曜星神兵！", new Color(1f, 0.28f, 0.38f));
                    }
                    else
                    {
                        p.AddArmor(2);
                        GameHUD.Instance?.ShowBanner("【血契怜悯】濒死之人获赐2层血甲！", Color.red);
                    }
                    break;

                case ShrineType.DiceOfFate:
                    float r = Random.value;
                    if (r < 0.35f)
                    {
                        GameManager.Instance.AddCrucibleShards(45, transform.position);
                        GameManager.Instance.AstralKeys += 2;
                        Pops("coin", "key");
                        GameHUD.Instance?.ShowBanner("【命运骰·大吉】天降横财！+45铸币 +2灵钥！", Color.yellow);
                    }
                    else if (r < 0.7f)
                    {
                        p.AcquireWeapon(WeaponCatalog.RollByRarity(RarityTier.B_Jade, RarityTier.S_Mythic));
                        GameManager.Instance.EntropyCurse++;
                        Pops("gun", "curse");
                        GameHUD.Instance?.ShowBanner("【命运骰·诡变】获赐秘宝神兵，但熵值诅咒+1！", Color.magenta);
                    }
                    else
                    {
                        p.RefillAllWeaponsAmmo();
                        p.BonusDamageMultiplier += 0.22f;
                        Pops("ammo", "atk");
                        GameHUD.Instance?.ShowBanner("【命运骰·锋芒】全弹药补满且全伤害永久+22%！", Color.cyan);
                    }
                    break;

                case ShrineType.SerenitySpring:
                    GameManager.Instance.EntropyCurse = Mathf.Max(0, GameManager.Instance.EntropyCurse - 3);
                    p.HealHalfHearts(4);
                    GameHUD.Instance?.ShowBanner("【净烬圣泉】涤荡3点熵值诅咒并恢复2颗整心！", new Color(0.4f, 1f, 0.8f));
                    break;

                case ShrineType.GlassCannon:
                    p.BonusDamageMultiplier += 0.55f;
                    p.AddArmor(2);
                    if (p.MaxHalfHearts > 2) p.MaxHalfHearts -= 2;
                    p.CurrentHalfHearts = Mathf.Min(p.CurrentHalfHearts, p.MaxHalfHearts);
                    GameHUD.Instance?.ShowBanner("【琉璃誓约】舍弃1心上限，换取+55%恐怖伤害与2层护甲！", new Color(0.55f, 0.9f, 1f));
                    break;

                case ShrineType.ChallengeTrial:
                    OwnerRoom.TriggerShrineChallengeAmbush();
                    GameHUD.Instance?.ShowBanner("【试炼战碑】击退黯蚀精英伏兵，赢取绯金圣柜！", new Color(1f, 0.55f, 0.2f));
                    break;

                case ShrineType.Keymaster:
                    GameManager.Instance.AstralKeys += 3;
                    GameManager.Instance.EntropyCurse += 1;
                    GameHUD.Instance?.ShowBanner("【锁匠神龛】获得3把星铸灵钥（熵值+1）！", Color.yellow);
                    break;

                case ShrineType.CompanionAltar:
                    p.AddFamiliarCompanion(Random.Range(0, PetSprite.Count));
                    GameHUD.Instance?.ShowBanner("【器灵祭坛】唤醒一只伴生器灵并肩作战！", Color.green);
                    break;

                case ShrineType.BlankEcho:
                    p.BonusEchoDuration += 0.8f;
                    p.BonusEchoShards += 5;
                    GameHUD.Instance?.ShowBanner("【回响共鸣碑】相位残影持续延长且折射飞刃+5！", Color.cyan);
                    break;

                case ShrineType.AmmoReforge:
                    p.UpgradeCurrentWeaponAtAnvil();
                    p.RefillAllWeaponsAmmo();
                    GameHUD.Instance?.ShowBanner("【百器熔铸碑】主武器免费升阶+25%威力并补满弹药！", new Color(1f, 0.7f, 0.2f));
                    break;

                default:
                    GameManager.Instance.EntropyCurse += 2;
                    p.BonusDamageMultiplier += 0.30f;
                    GameManager.Instance.AddCrucibleShards(35, transform.position);
                    GameHUD.Instance?.ShowBanner("【熵裂方尖碑】背负2点深渊熵咒，全伤害+30% & +35铸币！", new Color(0.85f, 0.3f, 1f));
                    break;
            }
        }

        public static string GetShrineTitleCn(ShrineType t)
        {
            return t switch
            {
                ShrineType.BloodPact => "【血契神龛·献心求器】",
                ShrineType.DiceOfFate => "【欺诈命运骰·未知吉凶】",
                ShrineType.SerenitySpring => "【净烬圣泉·涤咒回生】",
                ShrineType.GlassCannon => "【琉璃誓约·碎心极攻】",
                ShrineType.ChallengeTrial => "【试炼战碑·血战夺宝】",
                ShrineType.Keymaster => "【锁匠神龛·灵钥恩赐】",
                ShrineType.CompanionAltar => "【器灵祭坛·唤宠同行】",
                ShrineType.BlankEcho => "【回响共鸣碑·残影升华】",
                ShrineType.AmmoReforge => "【百器熔铸碑·神兵淬火】",
                _ => "【熵裂方尖碑·咒力狂飙】"
            };
        }

        private void ConsumeSelf()
        {
            IsOpened = true;
            if (_priceTagObj != null) Destroy(_priceTagObj);
            Destroy(gameObject);
        }
    }
}
