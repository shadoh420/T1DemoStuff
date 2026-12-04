using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public static class TribesHeldWeaponProfileV1
    {
        public const string EntitiesMountId = "entities";
        public const long EntitiesArchiveByteLength = 4879347;
        public const string EntitiesArchiveSha256 =
            "bc7a6144efc78452a9aeb07937a53b908203a5e70e7382139d49d88facbd1ad0";

        public const string BlasterShapePath = "energygun.dts";
        public const long BlasterShapeByteLength = 21202;
        public const string BlasterShapeSha256 =
            "a1965763c3ae9f789ceb6b3f8b4553c226203d250dd5a33fb66ce36d6d70e3d8";

        public const string ChaingunShapePath = "chaingun.dts";
        public const long ChaingunShapeByteLength = 26740;
        public const string ChaingunShapeSha256 =
            "410cd8f226540af931aff434e8740af4117d1b2cb093c8bd870766a35a5b48a5";

        public const string DiscShapePath = "disc.dts";
        public const long DiscShapeByteLength = 26838;
        public const string DiscShapeSha256 =
            "d2d6c57204b44c6807c21c12ea39343f417e47cc027d6550218618d321d1c5b4";

        public const string ElfShapePath = "shotgun.dts";
        public const long ElfShapeByteLength = 26268;
        public const string ElfShapeSha256 =
            "cfdfa58a526edbd559a828c0ac3f7e4be7b8edb7dd5e7db68a08b35e495b5d90";

        public const string GrenadeLauncherShapePath = "grenadel.dts";
        public const long GrenadeLauncherShapeByteLength = 22368;
        public const string GrenadeLauncherShapeSha256 =
            "f6c37bdc54f1a158156170a4262122638f024cd8fac0c49024a41211cda73a8e";

        public const string LaserRifleShapePath = "sniper.dts";
        public const long LaserRifleShapeByteLength = 23820;
        public const string LaserRifleShapeSha256 =
            "6b88f7cbc0880af7d0ad36aa696cf544ae3ebb6ec74b6a39ca7991ddf637578e";

        public const string MortarShapePath = "mortargun.dts";
        public const long MortarShapeByteLength = 27890;
        public const string MortarShapeSha256 =
            "e9fa8f3d0e40f49e73cf24487da7f009439838df66d137f8cca380244afdc57f";

        public const string PlasmaShapePath = "plasma.dts";
        public const long PlasmaShapeByteLength = 26874;
        public const string PlasmaShapeSha256 =
            "6d8ceaf0f39bedf885892aab085819e7466b07a312af29ed65a2abd7b42c1c33";

        public const string TargetingLaserShapePath = "paintgun.dts";
        public const long TargetingLaserShapeByteLength = 31552;
        public const string TargetingLaserShapeSha256 =
            "96fcc7727ed6612537a107f270a244ff3f43beec4bd99da582bdbb625bf6876d";

        public const string RepairShapePath = "repairgun.dts";
        public const long RepairShapeByteLength = 33566;
        public const string RepairShapeSha256 =
            "ebd56c9c97120501b4f22e436f69e7228d66d81f0809fdff0509017944f55f36";

        private static readonly IReadOnlyList<string> Paths =
            new ReadOnlyCollection<string>(new[]
            {
                BlasterShapePath,
                "energygun.png",
                "rpulse00.png",
                "rpulse01.png",
                "rpulse02.png",
                "rpulse03.png",
                "rpulse04.png",
                "rpulse05.png",
                "rpulse06.png",
                "rpulse07.png",
                "rpulse08.png",
                "rpulse09.png",
                ChaingunShapePath,
                "chaingun.png",
                "pulse.png",
                DiscShapePath,
                "disc.png",
                "shotgun.dts",
                "shotgun.png",
                "shotgunglow.png",
                "grenadel.dts",
                "grenade.png",
                "sniper.dts",
                "sniper.png",
                "las00.png",
                "las01.png",
                "las02.png",
                "las03.png",
                "las04.png",
                "las05.png",
                "mortargun.dts",
                "mortargun.png",
                "mort0000.png",
                "mort0001.png",
                "mort0002.png",
                "mort0003.png",
                "mort0004.png",
                "mort0005.png",
                "mort0006.png",
                "mort0007.png",
                "mort0008.png",
                "mort0009.png",
                "plasma.dts",
                "plasma.png",
                "paintgun.dts",
                "repairgun.png",
                "paint0.png",
                "paint1.png",
                "paint2.png",
                "paint3.png",
                "paint4.png",
                "repairgun.dts",
                "rlite03.png",
                "staff.png",
                "rlite02.png",
                "rlite01.png",
                "rlite00.png",
            });

        public static IReadOnlyList<string> DependencyPaths => Paths;

        public static bool TryCollectDependencies(
            TribesResourceCatalog catalog,
            ISet<string> dependencies,
            out TribesDiagnostic diagnostic)
        {
            if (catalog == null || dependencies == null)
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.InvalidArgument,
                    string.Empty,
                    0,
                    catalog == null ? "catalog" : "dependencies",
                    catalog == null
                        ? "active frozen catalog"
                        : "mutable dependency set",
                    "null");
                return false;
            }

            TribesMountIdentity entities = catalog.Mounts.FirstOrDefault(
                mount => string.Equals(
                    mount.MountId, EntitiesMountId,
                    StringComparison.Ordinal));
            if (entities == null ||
                entities.SourceByteLength != EntitiesArchiveByteLength ||
                !string.Equals(
                    entities.SourceSha256, EntitiesArchiveSha256,
                    StringComparison.Ordinal))
            {
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }

            if (!TryRequireShape(
                    catalog, BlasterShapePath, BlasterShapeByteLength,
                    BlasterShapeSha256, out diagnostic) ||
                !TryRequireShape(
                    catalog, ChaingunShapePath, ChaingunShapeByteLength,
                    ChaingunShapeSha256, out diagnostic) ||
                !TryRequireShape(
                    catalog, DiscShapePath, DiscShapeByteLength,
                    DiscShapeSha256, out diagnostic) ||
                !TryRequireShape(
                    catalog, ElfShapePath, ElfShapeByteLength,
                    ElfShapeSha256, out diagnostic) ||
                !TryRequireShape(
                    catalog, GrenadeLauncherShapePath, GrenadeLauncherShapeByteLength,
                    GrenadeLauncherShapeSha256, out diagnostic) ||
                !TryRequireShape(
                    catalog, LaserRifleShapePath, LaserRifleShapeByteLength,
                    LaserRifleShapeSha256, out diagnostic) ||
                !TryRequireShape(
                    catalog, MortarShapePath, MortarShapeByteLength,
                    MortarShapeSha256, out diagnostic) ||
                !TryRequireShape(
                    catalog, PlasmaShapePath, PlasmaShapeByteLength,
                    PlasmaShapeSha256, out diagnostic) ||
                !TryRequireShape(
                    catalog, TargetingLaserShapePath, TargetingLaserShapeByteLength,
                    TargetingLaserShapeSha256, out diagnostic) ||
                !TryRequireShape(
                    catalog, RepairShapePath, RepairShapeByteLength,
                    RepairShapeSha256, out diagnostic))
            {
                return false;
            }

            foreach (string path in Paths)
                if (!catalog.TryRead(path, out _, out diagnostic))
                    return false;
            foreach (string path in Paths)
                dependencies.Add(path);
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryRequireShape(
            TribesResourceCatalog catalog,
            string path,
            long expectedByteLength,
            string expectedSha256,
            out TribesDiagnostic diagnostic)
        {
            if (!catalog.TryRead(
                    path, out TribesSelectedResource resource,
                    out diagnostic))
                return false;
            if (resource.ByteLength == expectedByteLength &&
                string.Equals(
                    resource.Sha256, expectedSha256,
                    StringComparison.Ordinal))
                return true;

            diagnostic = new TribesDiagnostic(
                TribesDiagnosticCode.SourceIdentityMismatch,
                path,
                0,
                "heldWeapon.shapeIdentity",
                "bytes=" + expectedByteLength + ",sha256=" +
                    expectedSha256,
                "bytes=" + resource.ByteLength + ",sha256=" +
                    resource.Sha256);
            return false;
        }
    }
}
