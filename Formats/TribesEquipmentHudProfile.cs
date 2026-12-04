using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;

namespace ArenaPrototype.MapCompatibility.Tribes.Formats
{
    public static class TribesEquipmentHudProfileV1
    {
        public const int IconWidth = 24;
        public const int IconHeight = 18;
        public const string InterfaceMountId = "interface";
        public const string ShellCommonMountId = "shell-common";
        public const string FontsMountId = "fonts";
        public const long FontsArchiveByteLength = 732736;
        public const string FontsArchiveSha256 =
            "4f6c54ea1bd324ad7144b352dd2aab56778cdd702889e6e19927816d0cc8ba81";
        public const string InventoryFontStandardPath =
            "sf_yellow200_9b.pft";
        public const string InventoryFontHighlightPath = "sf_white_9b.pft";
        public const string InventoryFontDisabledPath = "sf_grey100_9b.pft";
        public const string ScoreFontStandardPath = "sf_white_10b.pft";
        public const string ScoreFontHighlightPath = "sf_yellow_10b.pft";
        public static readonly IReadOnlyList<string> ObjectiveFontPaths = Array.AsReadOnly(new[] { "sf_green_10b.pft", "sf_green_12.pft" });
        public static readonly IReadOnlyList<string> ChatFontPaths = Array.AsReadOnly(new[] {
            "if_w_10b.pft", "sf_red_10b.pft", ScoreFontHighlightPath, "if_g_10b.pft",
            "sf_white_6.pft", "sf_red_6.pft", "sf_yellow_6.pft", "sf_green_6.pft" });
        public const string MenuFontStandardPath = "sf_orange255_10.pft";
        public const string PlainPrintFontPath = "sf_orange214_10.pft";
        public const string MenuFontHighlightPath = "sf_white_10.pft";
        public const string WeaponAmmoFontOffPath = "if_dg_8.pft";
        public const string TargetRangeFontPath = "sf_white_7.pft";
        public const string LowResolutionTargetRangeFontPath = "sf_white_5.pft";
        public const string WeaponAmmoFontOnPath = "if_g_8.pft";
        public const string LowResolutionWeaponAmmoFontOffPath =
            "sf_dk_green_5.pft";
        public const string LowResolutionWeaponAmmoFontOnPath =
            "sf_green_5.pft";
        public const string InventoryFavoritePath = "I_Favorite.png";
        public const long ShellCommonArchiveByteLength = 38513;
        public const string ShellCommonArchiveSha256 =
            "4b6aaab6d897296bf846b1c631d7dcb7c2450d31d400894391fe0f48d7a6a592";
        public const long InventoryFavoriteByteLength = 142;
        public const string InventoryFavoriteSha256 =
            "c61db67b3ebe145ff0fec3e4a127581c6257039110bf2c0dd3cbd7107d7bcda3";
        public const string BlasterOffPath = "i_blaster_off.png";
        public const string BlasterOnPath = "i_blaster_on.png";
        public const string ChaingunOffPath = "i_chain_off.png";
        public const string ChaingunOnPath = "i_chain_on.png";
        public const string DiscOffPath = "i_disk_off.png";
        public const string DiscOnPath = "i_disk_on.png";
        public const string ElfOffPath = "I_energyrifle_off.png";
        public const string ElfOnPath = "I_energyrifle_on.png";
        public const string GrenadeLauncherOffPath = "I_grenade_off.png";
        public const string GrenadeLauncherOnPath = "I_grenade_on.png";
        public const string LaserRifleOffPath = "I_sniper_off.png";
        public const string LaserRifleOnPath = "I_sniper_on.png";
        public const string MortarOffPath = "I_mortar_off.png";
        public const string MortarOnPath = "I_mortar_on.png";
        public const string PlasmaOffPath = "I_plasma_off.png";
        public const string PlasmaOnPath = "I_plasma_on.png";
        public const string TargetingLaserOffPath = "I_targetlaser_off.png";
        public const string TargetingLaserOnPath = "I_targetlaser_on.png";
        public const string AmmoBackdropPath = "ammoSh.png";
        public const string LowResolutionAmmoBackdropPath = "lr_ammo.png";
        public const string InfinityOffPath = "I_Infinity_off.png";
        public const string InfinityOnPath = "I_Infinity_on.png";
        public const string LowResolutionInfinityOffPath =
            "lr_Infinity_off.png";
        public const string LowResolutionInfinityOnPath =
            "lr_Infinity_on.png";
        public const string CompassPath = "Compass.png";
        public const string SensorBasePath = "ping.png";
        public const string SensorPingLowPath = "HP_PingedLo.png";
        public const string SensorPingMediumPath = "HP_PingedMed.png";
        public const string SensorPingHighPath = "HP_PingedHi.png";
        public const string SensorSuppressedPath = "HP_Supressed.png";
        public const string ReticlePath = "H_Reticle.png";
        public const string LowResolutionReticlePath = "LR_H_Reticle.png";
        public const string HudBorderPath = "hudtrans.png";
        public const string HealthIconGreenPath = "HH_Icon_Green.png";
        public const string HealthIconRedPath = "HH_Icon_Red.png";
        public const string HealthEndGreenPath = "HH_End_Green.png";
        public const string HealthEndYellowPath = "HH_End_Yellow.png";
        public const string HealthEndRedPath = "HH_End_Red.png";
        public const string EnergyIconPath = "HJ_Icon_Green.png";
        public const string EnergyEndPath = "HJ_End_Green.png";
        public const string LowResolutionHudBorderPath = "lr_hudtrans.png";
        public const string LowResolutionHealthIconGreenPath =
            "LR_HH_Icon_Green.png";
        public const string LowResolutionHealthIconRedPath =
            "LR_HH_Icon_Red.png";
        public const string LowResolutionHealthEndGreenPath =
            "LR_HH_End_Green.png";
        public const string LowResolutionHealthEndYellowPath =
            "LR_HH_End_Yellow.png";
        public const string LowResolutionHealthEndRedPath =
            "LR_HH_End_Red.png";
        public const string LowResolutionEnergyIconPath =
            "LR_HJ_Icon_Green.png";
        public const string LowResolutionEnergyEndPath =
            "LR_HJ_End_Green.png";
        public const string MediumArmorShapePath = "marmor.dts";
        public const long MediumArmorShapeByteLength = 397142;
        public const string MediumArmorShapeSha256 =
            "8b6dedb28ce498223b6bad1998c5e6e3403a0aa18ac8c9c9458a77fb4aa11dc2";
        public const string HeavyArmorShapePath = "harmor.dts";
        public const long HeavyArmorShapeByteLength = 410146;
        public const string HeavyArmorShapeSha256 =
            "40501e3127568aa3ce2aa0e709aaa7e5f3afe524b1b089f870e4eede74609ce3";

        private static readonly IReadOnlyList<string> Paths =
            new ReadOnlyCollection<string>(new[]
            {
                BlasterOffPath,
                BlasterOnPath,
                ChaingunOffPath,
                ChaingunOnPath,
                DiscOffPath,
                DiscOnPath,
                ElfOffPath,
                ElfOnPath,
                GrenadeLauncherOffPath,
                GrenadeLauncherOnPath,
                LaserRifleOffPath,
                LaserRifleOnPath,
                MortarOffPath,
                MortarOnPath,
                PlasmaOffPath,
                PlasmaOnPath,
                TargetingLaserOffPath,
                TargetingLaserOnPath,
            });

        private static readonly IReadOnlyList<string> LowResolutionWeaponIcons =
            new ReadOnlyCollection<string>(new[]
            {
                "lr_blaster_off.png", "lr_blaster_on.png",
                "lr_chain_off.png", "lr_chain_on.png",
                "lr_disk_off.png", "lr_disk_on.png",
                "lr_energyrifle_off.png", "lr_energyrifle_on.png",
                "lr_grenade_off.png", "lr_grenade_on.png",
                "lr_sniper_off.png", "lr_sniper_on.png",
                "lr_mortar_off.png", "lr_mortar_on.png",
                "lr_plasma_off.png", "lr_plasma_on.png",
                "lr_targetlaser_off.png", "lr_targetlaser_on.png",
            });

        private static readonly IReadOnlyList<string> PackIcons =
            new ReadOnlyCollection<string>(new[]
            {
                "I_AMMOPACK_oFF.png", "I_AMMOPACK_oN.png",
                "I_DEPLOYABLE_off.png", "I_DEPLOYABLE_oN.png",
                "I_ENERGYPACK_off.png", "I_ENERGYPACK_oN.png",
                "I_REPAIRPACK_oFF.png", "I_REPAIRPACK_oN.png",
                "I_SENSORJAMERPACK_oFF.png", "I_SENSORJAMERPACK_oN.png",
                "I_SHIELDPACK_off.png", "I_SHIELDPACK_oN.png",
            });

        private static readonly IReadOnlyList<string> LowResolutionPackIcons =
            new ReadOnlyCollection<string>(new[]
            {
                "lr_AMMOPACK_oFF.png", "lr_AMMOPACK_oN.png",
                "lr_DEPLOYABLE_off.png", "lr_DEPLOYABLE_oN.png",
                "lr_ENERGYPACK_off.png", "lr_ENERGYPACK_oN.png",
                "lr_REPAIRPACK_oFF.png", "lr_REPAIRPACK_oN.png",
                "lr_SENSORJAMERPACK_oFF.png", "lr_SENSORJAMERPACK_oN.png",
                "lr_SHIELDPACK_off.png", "lr_SHIELDPACK_oN.png",
            });

        private static readonly IReadOnlyList<string> InterfaceTextures =
            new ReadOnlyCollection<string>(new[]
            {
                "CMDB_Map_DF.png", "CMDB_Map_ON.png",
                "CMDB_Objectives_DF.png", "CMDB_Objectives_ON.png",
                "CMDB_Inventory_DF.png", "CMDB_Inventory_ON.png",
                "CMDB_Cancel_DF.png", "CMDB_Cancel_ON.png",
                "CMDP_Players_DF.png", "CMDP_Players_ON.png",
                "CMDP_Controllables_DF.png", "CMDP_Controllables_ON.png",
                "CMDP_Objects_DF.png", "CMDP_Objects_ON.png",
                "CMDP_Overlay_DF.png", "CMDP_Overlay_ON.png",
                "CMDP_Camera_DF.png", "CMDP_Camera_ON.png",
                "CMDP_Report_DF.png", "CMDP_Report_ON.png",
                "CMDP_TakeControl_DF.png", "CMDP_TakeControl_ON.png",
                "CMDP_UnReport_DF.png", "CMDP_UnReport_ON.png",
                "MO_Zoom_DF.png", "MO_Zoom_ON.png",
                "MO_Center_DF.png", "MO_Center_ON.png",
                "MO_Radar_DF.png", "MO_Radar_ON.png",
                "MO_Items_DF.png", "MO_Items_ON.png",
                "MO_Obj_DF.png", "MO_Obj_ON.png",
                "BTN_Sell_DF.png", "BTN_Sell_NA.png", "BTN_Sell_ON.png",
                "BTN_Use_DF.png", "BTN_Use_NA.png", "BTN_Use_ON.png",
                "BTN_Drop_DF.png", "BTN_Drop_NA.png", "BTN_Drop_ON.png",
                "BTN_Buy_DF.png", "BTN_Buy_NA.png", "BTN_Buy_ON.png",
                "BTN_1_DF.png", "BTN_1_NA.png", "BTN_1_ON.png",
                "BTN_2_DF.png", "BTN_2_NA.png", "BTN_2_ON.png",
                "BTN_3_DF.png", "BTN_3_NA.png", "BTN_3_ON.png",
                "BTN_4_DF.png", "BTN_4_NA.png", "BTN_4_ON.png",
                "BTN_5_DF.png", "BTN_5_NA.png", "BTN_5_ON.png",
                "BTN_MarkFavorites_DF.png", "BTN_MarkFavorites_NA.png",
                "BTN_MarkFavorites_ON.png",
                "BTN_BuyFavorites_DF.png", "BTN_BuyFavorites_NA.png",
                "BTN_BuyFavorites_ON.png",
                "CmdViewCtrl.pba.000.png", "CmdViewCtrl.pba.001.png",
                "CmdViewCtrl.pba.002.png", "CmdViewCtrl.pba.003.png",
                "CmdViewCtrl.pba.004.png", "CmdViewCtrl.pba.005.png",
                "CmdViewCtrl.pba.006.png", "CmdViewCtrl.pba.007.png",
                "CmdViewCtrl.pba.008.png", "CmdViewCtrl.pba.009.png",
                "CmdViewCtrl.pba.010.png", "CmdViewCtrl.pba.011.png",
                "CmdViewCtrl.pba.012.png", "CmdViewCtrl.pba.013.png",
                "CmdViewCtrl.pba.014.png",
                "CmdWhereAmI.pba.000.png", "CmdWhereAmI.pba.001.png",
                "CmdWhereAmI.pba.002.png", "CmdWhereAmI.pba.003.png",
                "CmdWhereAmI.pba.004.png", "CmdWhereAmI.pba.005.png",
                "CmdWhereAmI.pba.006.png", "CmdWhereAmI.pba.007.png",
                "CmdIconsCtrl.pba.000.png", "CmdIconsCtrl.pba.001.png",
                "CmdIconsCtrl.pba.002.png", "CmdIconsCtrl.pba.003.png",
                "CmdIconsCtrl.pba.004.png", "CmdIconsCtrl.pba.005.png",
                "CmdIconsCtrl.pba.006.png", "CmdIconsCtrl.pba.007.png",
                "M_X_Target.png",
                "CMD_DamageLow.png", "CMD_DamageMed.png",
                "CMD_DamageHigh.png", "CMD_ItemActive.png",
                "CMD_ItemInactive.png", "CMD_OrderNone.png",
                "CMD_OrderPending.png", "CMD_OrderAck.png",
                "CmdListCtrl.pba.000.png", "CmdListCtrl.pba.001.png",
                "CmdListCtrl.pba.002.png", "CmdListCtrl.pba.003.png",
                "CmdListCtrl.pba.004.png", "CmdListCtrl.pba.005.png",
                "CmdListCtrl.pba.006.png", "CmdListCtrl.pba.007.png",
                "CmdListCtrl.pba.008.png", "CmdListCtrl.pba.009.png",
                "CmdListCtrl.pba.010.png", "CmdListCtrl.pba.011.png",
                "capturetheflag.png", "flag_atbase.png", "flag_enemycaptured.png",
                "findandret.png", "captureandhold.png", "defendanddest.png", "flag_neutral.png",
                "deathmatch.png", "skull_small.png", "skull_big.png",
                "towers_neutral.png", "tower_teamcontrol.png", "tower_enemycontrol.png", "item_ok.png", "item_damaged.png",
                "flag_notatbase.png",
                "M_camera_green.png", "M_camera_red.png",
                "M_generator_green.png", "M_generator_red.png",
                "M_marker_green.png", "M_marker_red.png",
                "M_motionsensor_green.png", "M_motionsensor_red.png",
                "M_player_green.png", "M_player_red.png",
                "M_radar_green.png", "M_radar_red.png",
                "M_sensorjammer_green.png", "M_sensorjammer_red.png",
                "M_station_green.png", "M_station_red.png",
                "M_turret_green.png", "M_turret_red.png",
                CompassPath, SensorBasePath,
                SensorPingLowPath, SensorPingMediumPath,
                SensorPingHighPath, SensorSuppressedPath,
                ReticlePath, LowResolutionReticlePath,
                HudBorderPath, HealthIconGreenPath, HealthIconRedPath,
                HealthEndGreenPath, HealthEndYellowPath, HealthEndRedPath,
                EnergyIconPath, EnergyEndPath,
                LowResolutionHudBorderPath,
                LowResolutionHealthIconGreenPath,
                LowResolutionHealthIconRedPath,
                LowResolutionHealthEndGreenPath,
                LowResolutionHealthEndYellowPath,
                LowResolutionHealthEndRedPath,
                LowResolutionEnergyIconPath,
                LowResolutionEnergyEndPath,
                AmmoBackdropPath, LowResolutionAmmoBackdropPath,
                InfinityOffPath, InfinityOnPath,
                LowResolutionInfinityOffPath,
                LowResolutionInfinityOnPath,
            });

        private static readonly IReadOnlyList<string> InventoryModels =
            new ReadOnlyCollection<string>(new[]
            {
                "larmor.dts", MediumArmorShapePath, HeavyArmorShapePath,
                "energygun.dts", "chaingun.dts", "disc.dts",
                "shotgun.dts", "grenadeL.dts", "sniper.dts",
                "mortargun.dts", "plasma.dts", "paintgun.dts",
                "jetPack.dts", "ammoPack.dts", "armorPack.dts",
                "sensorjampack.dts", "shieldPack.dts", "camera.dts",
                "ammounit_remote.dts", "invent_remote.dts",
                "sensor_jammer.dts", "sensor_small.dts",
                "radar_small.dts", "remoteturret.dts", "ammo1.dts",
                "plasammo.dts", "discammo.dts", "grenammo.dts",
                "mortarammo.dts", "grenade.dts", "mineammo.dts",
                "armorKit.dts",
            });

        private static readonly IReadOnlyList<string> InventoryScrollTextures =
            new ReadOnlyCollection<string>(new[]
            {
                "ShellScrollCtrl.pba.000.png",
                "ShellScrollCtrl.pba.001.png",
                "ShellScrollCtrl.pba.002.png",
                "ShellScrollCtrl.pba.003.png",
                "ShellScrollCtrl.pba.004.png",
                "ShellScrollCtrl.pba.005.png",
                "ShellScrollCtrl.pba.015.png",
                "ShellScrollCtrl.pba.016.png",
                "ShellScrollCtrl.pba.017.png",
                "ShellScrollCtrl.pba.021.png",
                "ShellScrollCtrl.pba.022.png",
                "ShellScrollCtrl.pba.023.png",
                "ShellScrollCtrl.pba.028.png",
                "ShellScrollCtrl.pba.029.png",
                "ShellScrollCtrl.pba.030.png",
            });

        private static readonly IReadOnlyList<string> InventoryFonts =
            new ReadOnlyCollection<string>(new[]
            {
                InventoryFontStandardPath,
                InventoryFontStandardPath + ".000.png",
                InventoryFontHighlightPath,
                InventoryFontHighlightPath + ".000.png",
                InventoryFontDisabledPath,
                InventoryFontDisabledPath + ".000.png",
                ScoreFontStandardPath,
                ScoreFontStandardPath + ".000.png",
                ScoreFontHighlightPath,
                ScoreFontHighlightPath + ".000.png",
                MenuFontStandardPath,
                MenuFontStandardPath + ".000.png",
                MenuFontHighlightPath,
                MenuFontHighlightPath + ".000.png",
            });

        private static readonly long[] InventoryFontByteLengths =
        {
            18780, 1638, 18780, 1638, 18780, 1638,
            18780, 1830, 21596, 3009, 21596, 3009, 21596, 3009,
        };

        private static readonly string[] InventoryFontSha256 =
        {
            "c96f4aef00cba2b57a93a40fbb0556c1a40c66f17f2d774fe3ddf5510b53859b",
            "4dc4fe45060dcfc65ef663b50a43683acc46a19a032b90b1f5833c8183d20c74",
            "c9329785ea2e02ac452d76178b46274eb656844d2fc17ebae7d5af060dbe16c0",
            "ae2d7da9ced4220473bd3d6d4a06aaf9152a58bd0d1dd09165bcbd049099c7ac",
            "b6c1beea4c1290a3be50fdc51a79f3d1c463776d54c61b8611260b902cce23b5",
            "b5d32a93deacbdcc366ae69217c814f9617b7a77fd829ef70680566809666b59",
            "171d637a20581a1407e108faa12fcf3abd2844d018859a040fea99f74cab4380",
            "f04ef276743f3fb3c903ee0fbd9d9d6a68c8ab046a919dd48f7dc0582732b52a",
            "68d9d19ff1f83cb4595c7586ad06dcec1c042a6e29b46c32834589529ad64ae6",
            "a119381fafb4303fbfb67b78552145ca58c34f21785a79407a50d42bd82ae6a1",
            "c4ef3e164cf5488cd207a5cb02c0199f18e69968631038d20a7e062753af5522",
            "0d52f05c24680d58ffcfd508ea33aded13238afbebd8f9aa5d062f100ec126cb",
            "fa6a9302adf0d179c9e43fc6c122ec1d20d7de2588e07f8f4bde26e886c55f1a",
            "e319c0458b9aeb7a1ecde1f4584d3e9807ccb890b99c4799e3f563c233cfd6ff",
        };

        private static readonly IReadOnlyList<string> WeaponAmmoFonts =
            new ReadOnlyCollection<string>(new[]
            {
                WeaponAmmoFontOffPath,
                WeaponAmmoFontOffPath + ".000.png",
                WeaponAmmoFontOnPath,
                WeaponAmmoFontOnPath + ".000.png",
                LowResolutionWeaponAmmoFontOffPath,
                LowResolutionWeaponAmmoFontOffPath + ".000.png",
                LowResolutionWeaponAmmoFontOnPath,
                LowResolutionWeaponAmmoFontOnPath + ".000.png",
                // Crosshair range text shares the small HUD font loader/cache.
                TargetRangeFontPath,
                TargetRangeFontPath + ".000.png",
                LowResolutionTargetRangeFontPath,
                LowResolutionTargetRangeFontPath + ".000.png",
            });

        private static readonly IReadOnlyList<string> WeaponAmmoFontView =
            new ReadOnlyCollection<string>(WeaponAmmoFonts.Take(8).ToArray());
        private static readonly IReadOnlyList<string> TargetRangeFontView =
            new ReadOnlyCollection<string>(WeaponAmmoFonts.Skip(8).ToArray());

        private static readonly long[] WeaponAmmoFontByteLengths =
        {
            18780, 1503, 18780, 1446, 6492, 764, 6492, 741,
            10588, 1167, 6492, 764,
        };

        private static readonly string[] WeaponAmmoFontSha256 =
        {
            "c066e6a02f401dd30172315657c4ad36bbdcf9dec815ad5fd00d1d66414f94c1",
            "f814110041dae413c9a7b0faa0779d80318fcc134d48d4d0ce46e4fd057e3c7c",
            "92e1d94e1324fc7f705b63bc131739e8e8cc82db5ea9a9bff749f1a41460a037",
            "834a1dceea0e3998146f7d896f047f8b09bdb79bcfe61867eb8a4b7b676b62de",
            "def16a9bde0e569968aae7a0060d0626d46b5df21c9885edf505d0bd91f718f0",
            "dab59d37b2c16f2989016079b7e3d452dd9eee665d99514739536bb688d16388",
            "30666bd4f647f46dd67773ea34d1a249d4d65ff7b5efdbb32f8b6d7e779b1d81",
            "15d3c2131072eb8070eac7469ac20473d677cd18f09bd37243d2d2da9c632b0d",
            "f91e08166bebbb7b99a479fd58a9fbb248c985cc0a209193a310c25db02dd917",
            "5503b80b66506a7a7f8ffe78dcb268fd1b8bd697f78d3f6347c855a98704a159",
            "a0565273adfa8c609d108d33c9f4db00c3d73c4acd224e92ccc620b01905d3bd",
            "fc5ed39c7b6e2614ac97b9bd1cd90f0cbaec6b966202ab3c6ce994b7b94a1bdf",
        };

        public static IReadOnlyList<string> DependencyPaths => Paths;
        public static IReadOnlyList<string> LowResolutionWeaponIconPaths =>
            LowResolutionWeaponIcons;
        public static IReadOnlyList<string> PackIconPaths => PackIcons;
        public static IReadOnlyList<string> LowResolutionPackIconPaths =>
            LowResolutionPackIcons;
        public static IReadOnlyList<string> InterfaceTexturePaths =>
            InterfaceTextures.Concat(LowResolutionWeaponIcons)
                .Concat(PackIcons).Concat(LowResolutionPackIcons).ToArray();
        public static IReadOnlyList<string> InventoryModelPaths =>
            InventoryModels;
        public static IReadOnlyList<string> InventoryScrollTexturePaths =>
            InventoryScrollTextures;
        public static IReadOnlyList<string> InventoryFontPaths =>
            InventoryFonts;
        public static IReadOnlyList<string> WeaponAmmoFontPaths =>
            WeaponAmmoFontView;
        public static IReadOnlyList<string> TargetRangeFontPaths =>
            TargetRangeFontView;

        public static bool UsesLowResolutionLayout(
            int canvasWidth, int canvasHeight) =>
            canvasWidth < 512 || canvasHeight < 384;

        internal static bool AllowsRawNonFiniteKeyframe(
            TribesInputSnapshot snapshot) =>
            snapshot != null &&
            (string.Equals(
                 snapshot.LogicalPath, MediumArmorShapePath,
                 StringComparison.OrdinalIgnoreCase) &&
             snapshot.ByteLength == MediumArmorShapeByteLength &&
             string.Equals(
                 snapshot.Sha256, MediumArmorShapeSha256,
                 StringComparison.Ordinal) ||
             string.Equals(
                 snapshot.LogicalPath, HeavyArmorShapePath,
                 StringComparison.OrdinalIgnoreCase) &&
             snapshot.ByteLength == HeavyArmorShapeByteLength &&
             string.Equals(
                 snapshot.Sha256, HeavyArmorShapeSha256,
                 StringComparison.Ordinal));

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
                    catalog == null ? "active frozen catalog" : "mutable dependency set",
                    "null");
                return false;
            }

            if (!catalog.Mounts.Any(mount => string.Equals(
                    mount.MountId, InterfaceMountId,
                    StringComparison.Ordinal)))
            {
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }

            foreach (string path in Paths)
            {
                if (!catalog.TryRead(
                        path, out TribesSelectedResource resource,
                        out diagnostic))
                    return false;
                using (var stream = new MemoryStream(
                           resource.ToArray(), writable: false))
                {
                    if (!TribesResourceDecoders.TryReadPng(
                            stream, path, out TribesPngImage image,
                            out diagnostic))
                        return false;
                    if (image.Width != IconWidth || image.Height != IconHeight)
                    {
                        diagnostic = new TribesDiagnostic(
                            TribesDiagnosticCode.CountOutOfRange,
                            path,
                            0,
                            "equipmentHudIcon.dimensions",
                            IconWidth + "x" + IconHeight,
                            image.Width + "x" + image.Height);
                        return false;
                    }
                }
            }

            foreach (string path in Paths)
                dependencies.Add(path);
            foreach (string path in InterfaceTexturePaths)
            {
                if (!catalog.TryRead(
                        path, out TribesSelectedResource resource,
                        out diagnostic))
                    return false;
                using var stream = new MemoryStream(
                    resource.ToArray(), writable: false);
                if (!TribesResourceDecoders.TryReadPng(
                        stream, path, out _, out diagnostic))
                    return false;
                dependencies.Add(path);
            }
            TribesMountIdentity shellCommon = catalog.Mounts.FirstOrDefault(
                mount => string.Equals(
                    mount.MountId, ShellCommonMountId,
                    StringComparison.Ordinal));
            if (shellCommon != null)
            {
                if (shellCommon.SourceByteLength !=
                        ShellCommonArchiveByteLength ||
                    !string.Equals(
                        shellCommon.SourceSha256,
                        ShellCommonArchiveSha256,
                        StringComparison.Ordinal))
                {
                    diagnostic = new TribesDiagnostic(
                        TribesDiagnosticCode.SourceIdentityMismatch,
                        InventoryFavoritePath, 0,
                        "inventoryFavorite.archiveIdentity",
                        ShellCommonArchiveByteLength + ":" +
                        ShellCommonArchiveSha256,
                        shellCommon.SourceByteLength + ":" +
                        shellCommon.SourceSha256);
                    return false;
                }
                if (!catalog.TryRead(
                        InventoryFavoritePath,
                        out TribesSelectedResource resource,
                        out diagnostic))
                    return false;
                if (!string.Equals(
                        resource.MountId, ShellCommonMountId,
                        StringComparison.Ordinal) ||
                    resource.ByteLength != InventoryFavoriteByteLength ||
                    !string.Equals(
                        resource.Sha256, InventoryFavoriteSha256,
                        StringComparison.Ordinal))
                {
                    diagnostic = new TribesDiagnostic(
                        TribesDiagnosticCode.SourceIdentityMismatch,
                        InventoryFavoritePath, 0,
                        "inventoryFavorite.identity",
                        InventoryFavoriteByteLength + ":" +
                        InventoryFavoriteSha256,
                        resource.ByteLength + ":" + resource.Sha256);
                    return false;
                }
                using var stream = new MemoryStream(
                    resource.ToArray(), writable: false);
                if (!TribesResourceDecoders.TryReadPng(
                        stream, InventoryFavoritePath,
                        out TribesPngImage image, out diagnostic))
                    return false;
                if (image.Width != 8 || image.Height != 8)
                {
                    diagnostic = new TribesDiagnostic(
                        TribesDiagnosticCode.CountOutOfRange,
                        InventoryFavoritePath, 0,
                        "inventoryFavorite.dimensions", "8x8",
                        image.Width + "x" + image.Height);
                    return false;
                }
                dependencies.Add(InventoryFavoritePath);
                foreach (string path in InventoryScrollTextures)
                {
                    if (!catalog.TryRead(
                            path, out resource, out diagnostic))
                        return false;
                    if (!string.Equals(
                            resource.MountId, ShellCommonMountId,
                            StringComparison.Ordinal))
                    {
                        diagnostic = new TribesDiagnostic(
                            TribesDiagnosticCode.SourceIdentityMismatch,
                            path, 0, "inventoryScroll.mount",
                            ShellCommonMountId, resource.MountId);
                        return false;
                    }
                    using var frameStream = new MemoryStream(
                        resource.ToArray(), writable: false);
                    if (!TribesResourceDecoders.TryReadPng(
                            frameStream, path, out _, out diagnostic))
                        return false;
                    dependencies.Add(path);
                }
            }
            TribesMountIdentity fonts = catalog.Mounts.FirstOrDefault(
                mount => string.Equals(
                    mount.MountId, FontsMountId,
                    StringComparison.Ordinal));
            if (fonts != null)
            {
                if (fonts.SourceByteLength != FontsArchiveByteLength ||
                    !string.Equals(
                        fonts.SourceSha256, FontsArchiveSha256,
                        StringComparison.Ordinal))
                {
                    diagnostic = new TribesDiagnostic(
                        TribesDiagnosticCode.SourceIdentityMismatch,
                        InventoryFontStandardPath, 0,
                        "inventoryFont.archiveIdentity",
                        FontsArchiveByteLength + ":" + FontsArchiveSha256,
                        fonts.SourceByteLength + ":" +
                        fonts.SourceSha256);
                    return false;
                }
                foreach (string path in ChatFontPaths.Concat(ObjectiveFontPaths).Append(PlainPrintFontPath))
                {
                    // The complete fonts archive was authenticated above. Capture both halves of each font.
                    string atlas = path + ".000.png";
                    if (!catalog.TryRead(path, out var glyphs, out diagnostic) ||
                        !catalog.TryRead(atlas, out var pixels, out diagnostic)) return false;
                    if (glyphs.MountId != FontsMountId || pixels.MountId != FontsMountId)
                    {
                        diagnostic = new TribesDiagnostic(TribesDiagnosticCode.SourceIdentityMismatch, path, 0,
                            "chatFont.mount", FontsMountId, glyphs.MountId + "/" + pixels.MountId);
                        return false;
                    }
                    dependencies.Add(path); dependencies.Add(atlas);
                }
                for (int index = 0; index < InventoryFonts.Count; index++)
                {
                    string path = InventoryFonts[index];
                    if (!catalog.TryRead(
                            path, out TribesSelectedResource resource,
                            out diagnostic) ||
                        !TryValidateInventoryFontResource(
                            resource, index, out diagnostic))
                        return false;
                    using var stream = new MemoryStream(
                        resource.ToArray(), writable: false);
                    if ((index & 1) == 0)
                    {
                        if (!TribesPftFontV1.TryRead(
                                stream, path, out _, out diagnostic))
                            return false;
                    }
                    else
                    {
                        if (!TribesResourceDecoders.TryReadPng(
                                stream, path, out TribesPngImage image,
                                out diagnostic))
                            return false;
                        int expectedWidth = index < 8 ? 128 : 256;
                        int expectedHeight = index < 8 ? 128 : 75;
                        if (image.Width != expectedWidth ||
                            image.Height != expectedHeight)
                        {
                            diagnostic = new TribesDiagnostic(
                                TribesDiagnosticCode.CountOutOfRange,
                                path, 0, "inventoryFont.dimensions",
                                expectedWidth + "x" + expectedHeight,
                                image.Width + "x" + image.Height);
                            return false;
                        }
                    }
                    dependencies.Add(path);
                }
                for (int index = 0; index < WeaponAmmoFonts.Count; index++)
                {
                    string path = WeaponAmmoFonts[index];
                    if (!catalog.TryRead(
                            path, out TribesSelectedResource resource,
                            out diagnostic) ||
                        !TryValidateWeaponAmmoFontResource(
                            resource, index, out diagnostic))
                        return false;
                    using var stream = new MemoryStream(
                        resource.ToArray(), writable: false);
                    if ((index & 1) == 0)
                    {
                        if (!TribesPftFontV1.TryRead(
                                stream, path, out _, out diagnostic))
                            return false;
                    }
                    else
                    {
                        if (!TribesResourceDecoders.TryReadPng(
                                stream, path, out TribesPngImage image,
                                out diagnostic))
                            return false;
                        int expectedWidth = index < 4 || index == 9 ? 128 : 64;
                        int expectedHeight = index < 4 ? 128 : 64;
                        if (image.Width != expectedWidth ||
                            image.Height != expectedHeight)
                        {
                            diagnostic = new TribesDiagnostic(
                                TribesDiagnosticCode.CountOutOfRange,
                                path, 0, "weaponAmmoFont.dimensions",
                                expectedWidth + "x" + expectedHeight,
                                image.Width + "x" + image.Height);
                            return false;
                        }
                    }
                    dependencies.Add(path);
                }
            }
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        public static bool TryReadInventoryFont(
            ITribesResourceSource source,
            string logicalPath,
            out TribesPftFontV1 font,
            out TribesDiagnostic diagnostic)
        {
            font = null;
            int index = -1;
            for (int candidate = 0;
                 candidate < InventoryFonts.Count; candidate += 2)
            {
                if (string.Equals(
                        logicalPath, InventoryFonts[candidate],
                        StringComparison.OrdinalIgnoreCase))
                {
                    index = candidate;
                    break;
                }
            }
            if (source == null || index < 0)
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.InvalidArgument,
                    logicalPath ?? string.Empty, 0, "inventoryFont",
                    "mounted exact T1 inventory font",
                    source == null ? "null source" : "unknown path");
                return false;
            }
            if (!source.TryRead(
                    InventoryFonts[index],
                    out TribesSelectedResource resource,
                    out diagnostic) ||
                !TryValidateInventoryFontResource(
                    resource, index, out diagnostic))
                return false;
            using var stream = new MemoryStream(
                resource.ToArray(), writable: false);
            return TribesPftFontV1.TryRead(
                stream, InventoryFonts[index], out font, out diagnostic);
        }

        public static bool TryReadWeaponAmmoFont(
            ITribesResourceSource source,
            string logicalPath,
            out TribesPftFontV1 font,
            out TribesDiagnostic diagnostic)
        {
            font = null;
            int index = -1;
            for (int candidate = 0;
                 candidate < WeaponAmmoFonts.Count; candidate += 2)
            {
                if (string.Equals(
                        logicalPath, WeaponAmmoFonts[candidate],
                        StringComparison.OrdinalIgnoreCase))
                {
                    index = candidate;
                    break;
                }
            }
            if (source == null || index < 0)
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.InvalidArgument,
                    logicalPath ?? string.Empty, 0, "weaponAmmoFont",
                    "mounted exact T1 weapon ammo font",
                    source == null ? "null source" : "unknown path");
                return false;
            }
            if (!source.TryRead(
                    WeaponAmmoFonts[index],
                    out TribesSelectedResource resource,
                    out diagnostic) ||
                !TryValidateWeaponAmmoFontResource(
                    resource, index, out diagnostic))
                return false;
            using var stream = new MemoryStream(
                resource.ToArray(), writable: false);
            return TribesPftFontV1.TryRead(
                stream, WeaponAmmoFonts[index], out font, out diagnostic);
        }

        private static bool TryValidateInventoryFontResource(
            TribesSelectedResource resource,
            int index,
            out TribesDiagnostic diagnostic)
        {
            string path = InventoryFonts[index];
            if (!string.Equals(
                    resource.MountId, FontsMountId,
                    StringComparison.Ordinal) ||
                resource.ByteLength != InventoryFontByteLengths[index] ||
                !string.Equals(
                    resource.Sha256, InventoryFontSha256[index],
                    StringComparison.Ordinal))
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.SourceIdentityMismatch,
                    path, 0, "inventoryFont.identity",
                    FontsMountId + ":" + InventoryFontByteLengths[index] +
                    ":" + InventoryFontSha256[index],
                    resource.MountId + ":" + resource.ByteLength + ":" +
                    resource.Sha256);
                return false;
            }
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        private static bool TryValidateWeaponAmmoFontResource(
            TribesSelectedResource resource,
            int index,
            out TribesDiagnostic diagnostic)
        {
            string path = WeaponAmmoFonts[index];
            if (!string.Equals(
                    resource.MountId, FontsMountId,
                    StringComparison.Ordinal) ||
                resource.ByteLength != WeaponAmmoFontByteLengths[index] ||
                !string.Equals(
                    resource.Sha256, WeaponAmmoFontSha256[index],
                    StringComparison.Ordinal))
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.SourceIdentityMismatch,
                    path, 0, "weaponAmmoFont.identity",
                    FontsMountId + ":" + WeaponAmmoFontByteLengths[index] +
                    ":" + WeaponAmmoFontSha256[index],
                    resource.MountId + ":" + resource.ByteLength + ":" +
                    resource.Sha256);
                return false;
            }
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }

        public static bool TryCollectInventoryModelDependencies(
            TribesResourceCatalog catalog,
            ISet<string> dependencies,
            out TribesDiagnostic diagnostic)
        {
            if (catalog == null || dependencies == null)
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.InvalidArgument);
                return false;
            }
            TribesMountIdentity entities = catalog.Mounts.FirstOrDefault(
                mount => string.Equals(
                    mount.MountId, TribesHeldWeaponProfileV1.EntitiesMountId,
                    StringComparison.Ordinal));
            if (entities == null ||
                entities.SourceByteLength !=
                    TribesHeldWeaponProfileV1.EntitiesArchiveByteLength ||
                !string.Equals(
                    entities.SourceSha256,
                    TribesHeldWeaponProfileV1.EntitiesArchiveSha256,
                    StringComparison.Ordinal))
            {
                diagnostic = new TribesDiagnostic(
                    TribesDiagnosticCode.None);
                return true;
            }
            foreach (string path in InventoryModels)
            {
                if (!catalog.TryRead(path, out _, out diagnostic))
                    return false;
                dependencies.Add(path);
            }
            diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
            return true;
        }
    }

    public readonly struct TribesPftGlyphV1
    {
        internal TribesPftGlyphV1(
            byte page, byte x, byte y, byte width, byte height,
            sbyte baseline)
        {
            Page = page;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Baseline = baseline;
        }

        public byte Page { get; }
        public byte X { get; }
        public byte Y { get; }
        public byte Width { get; }
        public byte Height { get; }
        public sbyte Baseline { get; }
    }

    public sealed class TribesPftFontV1
    {
        private readonly short[] _lookup;
        private readonly TribesPftGlyphV1[] _glyphs;

        private TribesPftFontV1(
            int flags, int height, int width, int baseline,
            int scaleX, int scaleY, int spacing, short lookupOffset,
            short[] lookup, TribesPftGlyphV1[] glyphs)
        {
            Flags = flags;
            Height = height;
            Width = width;
            Baseline = baseline;
            ScaleX = scaleX;
            ScaleY = scaleY;
            Spacing = spacing;
            LookupOffset = lookupOffset;
            _lookup = lookup;
            _glyphs = glyphs;
        }

        public int Flags { get; }
        public int Height { get; }
        public int Width { get; }
        public int Baseline { get; }
        public int ScaleX { get; }
        public int ScaleY { get; }
        public int Spacing { get; }
        public short LookupOffset { get; }
        public int CharacterCount => _glyphs.Length;

        public bool TryGetGlyph(char character, out TribesPftGlyphV1 glyph)
        {
            int lookupIndex = character - LookupOffset;
            if (lookupIndex >= 0 && lookupIndex < _lookup.Length)
            {
                int glyphIndex = _lookup[lookupIndex];
                if (glyphIndex >= 0 && glyphIndex < _glyphs.Length)
                {
                    glyph = _glyphs[glyphIndex];
                    return true;
                }
            }
            glyph = default;
            return false;
        }

        public static bool TryRead(
            Stream stream,
            string logicalPath,
            out TribesPftFontV1 font,
            out TribesDiagnostic diagnostic,
            TribesReadLimits limits = null)
        {
            font = null;
            if (!TribesInputSnapshot.TryCreate(
                    stream, logicalPath, limits ?? TribesReadLimits.Default,
                    out TribesInputSnapshot snapshot, out diagnostic))
                return false;
            try
            {
                TribesBoundedReader reader = snapshot.OpenReader();
                byte[] magic = reader.ReadBytes(0, 4, "magic");
                if (magic[0] != 'P' || magic[1] != 'F' ||
                    magic[2] != 'O' || magic[3] != 'N')
                    return Fail(snapshot, 0, "magic", "PFON", "mismatch",
                        out diagnostic);
                uint storedSize = reader.ReadUInt32LittleEndian(
                    4, "storedSize");
                if (storedSize != snapshot.ByteLength - 8)
                    return Fail(snapshot, 4, "storedSize",
                        (snapshot.ByteLength - 8).ToString(),
                        storedSize.ToString(), out diagnostic);
                int version = reader.ReadInt32LittleEndian(8, "version");
                if (version != 2)
                    return Fail(snapshot, 8, "version", "2",
                        version.ToString(), out diagnostic,
                        TribesDiagnosticCode.UnsupportedVersion);

                int flags = reader.ReadInt32LittleEndian(12, "flags");
                int characterCount = reader.ReadInt32LittleEndian(
                    20, "numChars");
                int height = reader.ReadInt32LittleEndian(24, "fontHeight");
                int width = reader.ReadInt32LittleEndian(28, "fontWidth");
                int baseline = reader.ReadInt32LittleEndian(40, "baseline");
                int scaleX = reader.ReadInt32LittleEndian(44, "scale.x");
                int scaleY = reader.ReadInt32LittleEndian(48, "scale.y");
                int spacing = reader.ReadInt32LittleEndian(52, "spacing");
                short lookupCount = reader.ReadInt16LittleEndian(
                    56, "lookupSize");
                short lookupOffset = reader.ReadInt16LittleEndian(
                    58, "lookupOffset");
                if (characterCount <= 0 || characterCount > 65536 ||
                    lookupCount <= 0 || height <= 0 || width <= 0)
                    return Fail(snapshot, 20, "fontCounts",
                        "positive bounded font metrics",
                        characterCount + ":" + lookupCount + ":" +
                        width + "x" + height, out diagnostic,
                        TribesDiagnosticCode.CountOutOfRange);

                int lookupBytes = checked(lookupCount * 2);
                int glyphOffset = checked(60 + lookupBytes);
                int glyphBytes = checked(characterCount * 8);
                reader.ReadBytes(glyphOffset, glyphBytes, "glyphTable");
                var lookup = new short[lookupCount];
                for (int index = 0; index < lookup.Length; index++)
                {
                    lookup[index] = reader.ReadInt16LittleEndian(
                        60 + index * 2, "lookup");
                    if (lookup[index] < -1 ||
                        lookup[index] >= characterCount)
                        return Fail(snapshot, 60 + index * 2, "lookup",
                            "-1 or glyph index", lookup[index].ToString(),
                            out diagnostic,
                            TribesDiagnosticCode.OffsetOutOfRange);
                }
                var glyphs = new TribesPftGlyphV1[characterCount];
                for (int index = 0; index < glyphs.Length; index++)
                {
                    int offset = glyphOffset + index * 8;
                    glyphs[index] = new TribesPftGlyphV1(
                        reader.ReadByte(offset, "glyph.page"),
                        reader.ReadByte(offset + 1, "glyph.x"),
                        reader.ReadByte(offset + 2, "glyph.y"),
                        reader.ReadByte(offset + 3, "glyph.width"),
                        reader.ReadByte(offset + 4, "glyph.height"),
                        unchecked((sbyte)reader.ReadByte(
                            offset + 5, "glyph.baseline")));
                }
                font = new TribesPftFontV1(
                    flags, height, width, baseline, scaleX, scaleY, spacing,
                    lookupOffset, lookup, glyphs);
                diagnostic = new TribesDiagnostic(TribesDiagnosticCode.None);
                return true;
            }
            catch (TribesFormatException exception)
            {
                diagnostic = exception.Diagnostic;
                return false;
            }
            catch (OverflowException)
            {
                return Fail(snapshot, 0, "fontLayout", "bounded layout",
                    "overflow", out diagnostic,
                    TribesDiagnosticCode.CountOutOfRange);
            }
        }

        private static bool Fail(
            TribesInputSnapshot snapshot,
            long offset,
            string field,
            string expected,
            string actual,
            out TribesDiagnostic diagnostic,
            TribesDiagnosticCode code = TribesDiagnosticCode.MalformedHeader)
        {
            diagnostic = new TribesDiagnostic(
                code, snapshot.LogicalPath, offset, field, expected, actual);
            return false;
        }
    }
}
