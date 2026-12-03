// Read the data blocks that describe game objects.
using System.Text;

namespace ArenaPrototype.MapCompatibility.Tribes.Wire
{
    public sealed partial class TribesClientStream
    {
        public System.Action<string> Trace;

        public static readonly string[] GroupNames =
        {
            "SoundProfile", "Sound", "DamageSkin", "Armor", "StaticShape", "Item", "ItemImage", "Moveable",
            "Sensor", "Vehicle", "Flier", "Tank", "Hover", "Projectile", "Bullet", "Grenade", "Rocket", "Laser",
            "InteriorShape", "Turret", "Explosion", "Marker", "Debris", "Mine", "TargetLaser", "SeekingMissile",
            "Trigger", "Car", "Lightning", "RepairEffect",
        };

        sealed class Fields
        {
            readonly TribesBitReader r;
            readonly TribesClientStream s;
            readonly StringBuilder line;
            public Fields(TribesBitReader r, TribesClientStream s, bool trace) { this.r = r; this.s = s; line = trace ? new StringBuilder() : null; }
            public TribesBitReader R => r;
            public string Shape;
            public string Description;
            T Note<T>(string name, T v) { line?.Append(' ').Append(name).Append('=').Append(v); return v; }
            public float F(string n) => Note(n, r.F32());
            public int I(string n) => Note(n, (int)r.UInt(32));
            public int B(string n) => Note(n, r.Int(8));
            public bool Flag(string n) => Note(n, r.Flag());
            public int U(string n, int bits) => Note(n, r.Int(bits));
            public int SI(string n, int bits) => Note(n, r.SignedInt(bits));
            public float UF(string n, int bits) => Note(n, r.UnitFloat(bits));
            public float SignedUF(string n, int bits) => Note(n, r.SignedUnitFloat(bits));
            public string S(string n)
            {
                string v = r.String();
                if (Shape == null && (n == "shape" || n == "fileName")) Shape = v;
                if (Description == null && n == "description") Description = v;
                return Note(n, "\"" + v + "\"");
            }
            public int Block(string n, int group) => Note(n, s.BlockId(r, group));
            public (float X, float Y, float Z) Vec(string n) => (F(n + ".x"), F(n + ".y"), F(n + ".z"));
            public void Raw(string n, int bits) { var sb = new StringBuilder(); for (int i = 0; i < bits; i++) sb.Append(r.Flag() ? '1' : '0'); Note(n, sb.ToString()); }
            public override string ToString() => line?.ToString();
        }

        const int GSoundProfile = 0, GSound = 1, GDamageSkin = 2, GExplosion = 20;

        void ReadDataBlock(TribesBitReader r, int group, int block)
        {
            int start = r.Position;
            var f = new Fields(r, this, Trace != null);
            try { ReadDataBlockFields(r, f, group, block); }
            catch (TribesDecodeException)
            {
                Trace?.Invoke($"DB {group} @{start} PARTIAL{f}");
                throw;
            }
            if (f.Shape != null) DataShapes[(group, block)] = f.Shape;
            Trace?.Invoke($"DB {group}:{(group < GroupNames.Length ? GroupNames[group] : "?")} @{start} bits={r.Position - start}{f}");
        }

        public readonly System.Collections.Generic.Dictionary<(int Group, int Block), string> DataShapes =
            new System.Collections.Generic.Dictionary<(int, int), string>();

        public string ShapeOf(TribesGhost g) =>
            g.DataGroup >= 0 && DataShapes.TryGetValue((g.DataGroup, g.DataBlock), out var s) ? s : null;

        void ReadDataBlockFields(TribesBitReader r, Fields f, int group, int block)
        {
            switch (group)
            {
                case GSoundProfile:
                    f.U("flags", 6); f.UF("volume", 10);
                    if (f.Flag("cone.in")) f.UF("in", 10);
                    if (f.Flag("cone.out")) f.UF("out", 10);
                    if (f.Flag("cone.vec")) { f.SignedUF("x", 10); f.SignedUF("y", 10); f.Flag("zneg"); }
                    if (f.Flag("cone.outvol")) f.F("outvol");
                    if (f.Flag("min")) f.F("min");
                    if (f.Flag("max")) f.F("max");
                    break;
                case GSound:
                    SoundNames[block] = Str(f, "wav"); f.UF("priority", 6); f.Block("profile", GSoundProfile);
                    break;
                case GDamageSkin:
                    for (int i = 0; i < 10; i++) f.S("bmp" + i);
                    break;
                case 3:
                {
                    var a = new TribesArmorData { MaxEnergy = ShapeBaseData(f) };
                    a.Shape = f.Shape;
                    f.S("flameShape");
                    for (int i = 0; i < AnimCount; i++)
                    {
                        f.S("anim" + i);
                        if (f.Flag("snd")) f.Block("sound", GSound);
                        f.Flag("dir"); f.U("view", 4); f.U("prio", 4);
                    }
                    a.MinDamageSpeed = f.F("minDamageSpeed"); a.JetEnergyDrain = f.F("jetEnergyDrain");
                    a.MaxForwardSpeed = TribesArmorData.Recover(f.UF("maxFwd", 10), 10, 64f);
                    a.MaxBackwardSpeed = TribesArmorData.Recover(f.UF("maxBack", 10), 10, 64f);
                    a.MaxSideSpeed = TribesArmorData.Recover(f.UF("maxSide", 10), 10, 64f);
                    a.CanCrouch = f.Flag("canCrouch");
                    a.JetSideForceFactor = TribesArmorData.Recover(f.UF("jetSideForce", 8), 8);
                    a.GroundForce = f.F("groundForce"); a.GroundTraction = f.F("groundTraction");
                    a.MaxJetForwardVelocity = f.F("maxJetFwdVel");
                    a.JumpSurfaceMinDot = TribesArmorData.Recover(f.UF("jumpMinDot", 8), 8);
                    a.JumpImpulse = f.F("jumpImpulse"); a.Mass = f.F("mass"); a.Drag = f.F("drag");
                    f.Raw("density?", 32);
                    a.JetForce = f.F("jetForce");
                    f.Block("jetSound", GSound);
                    for (int i = 0; i < FootSoundCount; i++) { f.Block("rFoot", GSound); f.Block("lFoot", GSound); }
                    f.I("footPrint0"); f.I("footPrint1");
                    a.BoxWidth = f.F("boxWidth"); a.BoxDepth = f.F("boxDepth");
                    a.BoxNormalHeight = f.F("boxNormalHeight"); a.BoxCrouchHeight = f.F("boxCrouchHeight");
                    Armors[block] = a;
                    break;
                }
                case 4:
                    if (StaticBaseData(f)) NoCollision.Add((group, block));
                    break;
                case 5:
                    Items[block] = ItemData(f);
                    break;
                case 6:
                    GameBaseData(f);
                    f.S("shape"); f.I("projType"); f.I("projData"); f.I("mountPoint"); f.Vec("mountOffset"); f.Vec("mountRotation");
                    f.Flag("firstPerson"); f.I("weaponType"); ImageAmmoTypes[block] = f.I("ammoType");
                    f.F("activateTime"); f.F("fireTime"); f.F("reloadTime"); f.F("spinUpTime"); f.F("spinDownTime"); f.F("mass");
                    for (int i = 0; i < 6; i++) f.Block("sfx" + i, GSound);
                    f.I("lightType"); f.F("lightRadius"); f.F("lightTime"); f.Vec("lightColor");
                    f.F("minEnergy"); f.F("maxEnergy");
                    break;
                case 7:
                    StaticBaseData(f);
                    f.Flag("displace"); f.Flag("blockFwd"); f.Flag("blockBack");
                    for (int i = 0; i < 4; i++) f.Block("sfx" + i, GSound);
                    f.F("speed");
                    break;
                case 8:
                    SensorData(f);
                    break;
                case 9:
                    VehicleData(f);
                    break;
                case 10:
                    VehicleData(f);
                    f.F("maxBank"); f.F("maxPitch"); f.F("lift"); f.F("maxAlt"); f.F("maxVertical"); f.F("accel"); f.F("groundDamageScale");
                    break;
                case 13:
                    ProjectileData(f);
                    break;
                case 14:
                    ProjectileData(f); f.F("rotationPeriod"); f.I("bulletHole"); f.F("tracerLength");
                    break;
                case 15:
                    ProjectileData(f); f.F("elasticity"); f.S("smoke");
                    break;
                case 16:
                    ProjectileData(f); f.I("trailType"); f.S("trail"); f.F("trailLength"); f.F("trailWidth");
                    break;
                case 17:
                case 24:
                    ProjectileData(f); f.S("bitmap"); f.S("hitShape"); f.Flag("detach");
                    break;
                case 18:
                    GameBaseData(f); f.S("fileName");
                    break;
                case 19:
                    SensorData(f);
                    f.I("projType"); f.I("projData"); f.F("gunRange"); f.F("speed"); f.F("speedModifier"); f.F("fov");
                    for (int i = 0; i < 4; i++) f.Block("sfx" + i, GSound);
                    f.Flag("sustained");
                    break;
                case GExplosion:
                    GameBaseData(f); f.S("shape"); f.I("sound"); f.F("timeScale");
                    f.Flag("faceCamera"); f.Flag("randomSpin");
                    if (f.Flag("light"))
                    {
                        f.F("lightRange"); f.I("t0"); f.I("t1");
                        for (int i = 0; i < 9; i++) f.F("color");
                        f.Vec("rad");
                    }
                    f.Flag("shift");
                    break;
                case 21:
                    GameBaseData(f); f.S("fileName");
                    break;
                case 22:
                    GameBaseData(f); f.I("type"); f.S("shape"); f.I("imageType"); f.I("imageSort");
                    f.F("mass"); f.F("elasticity"); f.F("friction"); f.Vec("center"); f.I("collisionMask"); f.I("knockMask");
                    f.I("animSeq"); f.F("animRestart"); f.F("minTimeout"); f.F("maxTimeout"); f.F("explodeOnBounce");
                    f.F("damage"); f.F("damageThreshold"); f.I("spawnMask"); f.F("spawnStrength"); f.F("spawnRadius");
                    f.I("spawnExplosion"); f.F("p"); f.Flag("explodeOnRest"); f.U("collisionDetail", 2);
                    break;
                case 23:
                    ItemData(f);
                    break;
                case 25:
                    ProjectileData(f); f.F("specialTime"); f.F("seekRadius"); f.F("nonSeekRadius");
                    break;
                case 26:
                    GameBaseData(f);
                    break;
                case 28:
                case 29:
                    ProjectileData(f); f.I("divisions"); f.I("segments"); f.I("updateTime"); f.F("skip"); f.F("displaceBias"); f.F("beamWidth"); f.S("bitmap");
                    break;
                default:
                    throw new TribesDecodeException("unknown datablock group " + group, r.Position);
            }
        }

        const int AnimCount = 51, FootSoundCount = 15;

        void GameBaseData(Fields f) { f.SI("mapFilter", 8); f.S("mapIcon"); f.S("description"); }

        float ShapeBaseData(Fields f)
        {
            GameBaseData(f);
            f.S("shape"); f.S("shield"); f.Block("sfxShield", GSound); f.U("shadowMask", 8);
            f.Block("explosion", GExplosion); f.Block("damageSkin", GDamageSkin); f.I("debris");
            float maxEnergy = f.F("maxEnergy");
            for (int i = 0; i < 16; i++)
                if (f.Flag("seq" + i)) { f.S("seq"); f.Block("sound", GSound); }
            f.Flag("perspective");
            return maxEnergy;
        }

        bool StaticBaseData(Fields f)
        {
            ShapeBaseData(f);
            f.Block("ambient", GSound); f.Flag("translucent");
            return f.Flag("noCollision");
        }

        public readonly System.Collections.Generic.HashSet<(int Group, int Block)> NoCollision =
            new System.Collections.Generic.HashSet<(int, int)>();

        void SensorData(Fields f)
        {
            StaticBaseData(f);
            f.I("range"); f.I("doppler"); f.Flag("supression"); f.Flag("pinger");
        }

        public readonly System.Collections.Generic.Dictionary<int, TribesItemData> Items =
            new System.Collections.Generic.Dictionary<int, TribesItemData>();
        public readonly System.Collections.Generic.Dictionary<int, int> ImageAmmoTypes = new System.Collections.Generic.Dictionary<int, int>();

        TribesItemData ItemData(Fields f)
        {
            ShapeBaseData(f);
            var item = new TribesItemData { Description = f.Description, Image = f.I("image") };
            f.I("price"); f.F("mass"); f.F("drag"); f.F("density"); f.F("friction"); f.F("elasticity");
            f.S("hudIcon"); f.Flag("showInv"); f.Flag("showBar"); f.Flag("hilite"); item.Kind = Str(f, "type");
            f.I("lightType"); f.F("lightRadius"); f.F("lightTime"); f.Vec("lightColor");
            return item;
        }

        void VehicleData(Fields f)
        {
            StaticBaseData(f);
            f.F("mass"); f.F("drag"); f.F("density"); f.F("maxSpeed"); f.F("minSpeed"); f.B("visibleDriver"); f.I("driverPose");
            for (int i = 0; i < 6; i++) f.Block("sfx" + i, GSound);
            for (int i = 0; i < 4; i++) f.Vec("suspension");
        }

        void ProjectileData(Fields f)
        {
            GameBaseData(f);
            f.S("shape"); f.I("explosion"); f.I("expRand"); f.Flag("collideOwner"); f.I("graceMs"); f.F("radius"); f.F("mass");
            f.F("muzzleVel"); f.F("terminalVel"); f.F("accel"); f.F("totalTime"); f.F("liveTime"); f.F("specialTime");
            f.Flag("special"); f.F("lightRange"); f.F("r"); f.F("g"); f.F("b"); f.I("sound"); f.F("explosionRadius");
        }
    }
}
