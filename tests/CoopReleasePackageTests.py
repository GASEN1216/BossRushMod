"""候选包工具的执行反例；不读取真实资源、DLL、凭据或玩家存档（只读仓库里的发布信息模板核对版本号）。

在临时目录执行生产打包函数，使用合成 MZ 文件、PNG 头、bundle 头和
不透明配置字节。证明拣选/拒绝/摘要/不覆盖行为，合成文件不代表真实
CLR 程序集、Unity bundle 或可解码 PNG，不能作为编译或 L3 证据。
"""
from pathlib import Path
import hashlib
import json
import os
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import package_coop_release as package
from check_dll_identifiers import IDENTIFIERS


INFO = ("name = BossRushCoop\ndisplayName = 联机候选\n"
        "description = synthetic fixture\nversion = " + package.VERSION + "\ntags = Gameplay\n")


class CoopReleasePackageTests(unittest.TestCase):
    def setUp(self):
        # 全量守卫可能把 TEMP 设在另一个版本的源码树内。它的根 info.ini 会触发
        # 打包工具的真实防覆盖保护。把合成夹具移到工作树旁，保留生产路径检查。
        scratch = Path(tempfile.gettempdir()).resolve()
        if any((p / "info.ini").is_file() for p in (scratch, *scratch.parents)):
            scratch = package.ROOT.parent
        self.temp = tempfile.TemporaryDirectory(prefix="br-pkg-", dir=scratch)
        self.addCleanup(self.temp.cleanup)
        self.base = Path(self.temp.name)
        self.source = self.base / "source"
        self.source.mkdir()
        self.staging = self.base / "candidate"
        self.core = self.write("compiled/BossRush.dll", b"MZ\x00formal-fixture-core")
        self.entry = self.write("compiled/BossRushCoop.dll", b"MZ\x00synthetic-entry")
        self.template = self.write("tools/coop_release_info.ini", INFO)
        self.root_info = self.write("info.ini", INFO)
        self.write("preview.png", package.PNG_SIGNATURE + b"preview")
        self.bundles = ["Assets/Items/real_item", "Assets/ui/production_icons"]
        self.bundle_manifest = self.write("tools/resource_release_manifest.json", json.dumps({
            "schema": 2, "bundles": self.bundles,
            "targetBundlePolicy": {"rejectUnlisted": True},
        }))
        for relative in self.bundles:
            self.write(relative, b"UnityFS\x00opaque-fixture-bundle")
        self.write("tools/production_icon_manifest.json", json.dumps({
            "schema": 1, "icons": [{"path": "Assets/Icons/production.png"}],
        }))
        self.write("Assets/Icons/production.png", package.PNG_SIGNATURE + b"production")
        self.write("Assets/Items/letter.jpg", b"synthetic-letter-art")
        self.write("Assets/Items/fallback.png", package.PNG_SIGNATURE + b"fallback")
        self.write("Assets/Data/ModeH/catalog.json", '{"fixture":1}')
        self.write("Assets/SpawnPoints/scene.json", "{}")
        self.write("Assets/Collectibles/Models/test.brcm", b"synthetic-model")
        self.write("Assets/Bestiary/Bodies/family/part_00.brcm", b"synthetic-body-part")
        self.write("Assets/Bestiary/Bodies/stormlord/ribbon.png", package.PNG_SIGNATURE + b"ribbon")
        self.write("Assets/Bestiary/Hollow/hall.brcm", b"synthetic-hall-piece")
        self.write("Assets/Bestiary/Hollow/hall_map.png", package.PNG_SIGNATURE + b"hall-map")
        self.write("Assets/Moonwatch/Models/prop.brcm", b"synthetic-moonwatch-prop")
        self.write("Assets/Moonwatch/moonwatch_greens.bytes", b"synthetic-greens-table")
        self.write("Assets/ZombieMode/BossGear/helm.brcm", b"synthetic-boss-gear")
        self.write("Assets/Sounds/nested/cue.wav", b"RIFFfixture")
        for name in ("dragonToSecond.mp3", "hurt.mp3", "ngm.mp3"):
            self.write("Assets/" + name, b"ID3synthetic-root-audio-" + name.encode("ascii"))
        self.write("WikiContent/catalog.tsv", "path\ttitle\n")
        self.write("WikiContent/条目.md", "# 合成条目\n")
        self.write("Assets/cutscenes/marriage_fixture.mp4", b"synthetic-video")
        self.opaque = b"FIXTURE_OPAQUE_CONFIGURATION_NEVER_REPORT_CONTENTS\x00\xff"
        self.write("Assets/config/wish_config.dat", self.opaque)

    def write(self, relative, value):
        path = self.source / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(value.encode("utf-8") if isinstance(value, str) else value)
        return path

    def build(self, **kwargs):
        return package.package_release(self.source, self.core, self.entry, self.staging, **kwargs)

    @unittest.skipUnless(os.name == "nt", "Windows deploy metadata helper")
    def test_build_deploy_preserves_registered_identity_and_refuses_wrong_target(self):
        installed = self.source / "installed" / "info.ini"
        output = self.source / "compiled" / "coop-deploy-info.ini"
        helper = package.ROOT / "tools" / "Prepare-CoopDeployMetadata.ps1"
        command = [
            "powershell.exe", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
            "-File", str(helper), "-Template", str(self.template), "-Installed", str(installed),
            "-Output", str(output),
        ]

        subprocess.run(command, check=True, capture_output=True)
        self.assertEqual(output.read_bytes(), self.template.read_bytes())
        original = (INFO.replace(package.VERSION, "1.1.0")
                    + "publishedFileId = 3822961339\nworkshopMetadata = 留存 1.1.0\n")
        self.write("installed/info.ini", original)
        subprocess.run(command, check=True, capture_output=True)
        self.assertEqual(output.read_bytes(),
                         original.replace("version = 1.1.0", "version = " + package.VERSION).encode("utf-8"))
        self.assertEqual(installed.read_bytes(), original.encode("utf-8"))

        for wrong in (original.replace("3822961339", "3612465423"),
                      original.replace("name = BossRushCoop", "name = BossRush"),
                      original + "publishedFileId = 0\n"):
            with self.subTest(metadata=wrong):
                self.write("installed/info.ini", wrong)
                output.write_bytes(b"not prepared")
                result = subprocess.run(command, capture_output=True)
                self.assertNotEqual(result.returncode, 0)
                self.assertEqual(output.read_bytes(), b"not prepared")
                self.assertEqual(installed.read_bytes(), wrong.encode("utf-8"))

    def test_selection_and_all_hashes_with_reports_outside_assets(self):
        for relative in ("Assets/Items/extra_bundle", "Assets/Items/thirdparty.dll",
                         "Assets/Data/archive/old.json", "Assets/Data/ignored.json.meta",
                         "WikiContent/source.cs", "Assets/ArtSource/source.blend"):
            self.write(relative, b"UnityFS\x00must-not-copy")
        result = self.build()
        actual = {path.relative_to(self.staging).as_posix()
                  for path in self.staging.rglob("*") if path.is_file()}
        expected = set(self.bundles) | {
            "BossRush.dll", "BossRushCoop.dll", "info.ini", "preview.png",
            "Assets/Icons/production.png", "Assets/Items/fallback.png",
            "Assets/Data/ModeH/catalog.json", "Assets/SpawnPoints/scene.json",
            "Assets/Sounds/nested/cue.wav", "Assets/Items/letter.jpg", "Assets/Collectibles/Models/test.brcm", "WikiContent/catalog.tsv", "WikiContent/条目.md",
            "Assets/Bestiary/Bodies/family/part_00.brcm", "Assets/Bestiary/Bodies/stormlord/ribbon.png",
            "Assets/Bestiary/Hollow/hall.brcm", "Assets/Bestiary/Hollow/hall_map.png",
            "Assets/Moonwatch/Models/prop.brcm", "Assets/Moonwatch/moonwatch_greens.bytes", "Assets/ZombieMode/BossGear/helm.brcm",
            "Assets/dragonToSecond.mp3", "Assets/hurt.mp3", "Assets/ngm.mp3",
            "Assets/cutscenes/marriage_fixture.mp4", "Assets/config/wish_config.dat",
        }
        self.assertEqual(actual, expected)
        manifest_path = Path(result["manifest"])
        notes_path = Path(result["notes"])
        self.assertEqual(manifest_path.parent, self.staging.parent)
        self.assertEqual(notes_path.parent, self.staging.parent)
        report = json.loads(manifest_path.read_text(encoding="utf-8"))
        self.assertEqual({item["path"] for item in report["files"]}, expected)
        for item in report["files"]:
            data = (self.staging / item["path"]).read_bytes()
            self.assertEqual(item["bytes"], len(data))
            self.assertEqual(item["sha256"], hashlib.sha256(data).hexdigest().upper())
            self.assertNotIn("source", item)
        self.assertEqual((self.staging / "Assets/config/wish_config.dat").read_bytes(), self.opaque)
        self.assertNotIn(self.opaque.split(b"\x00")[0], manifest_path.read_bytes() + notes_path.read_bytes())
        self.assertEqual({item["workshopId"] for item in report["dependencies"]},
                         {"3591341282", "3591339491", "3589088839"})
        self.assertNotIn("3588386576", notes_path.read_text(encoding="utf-8"))

    def test_missing_or_empty_root_audio_refuses_before_creating_candidate(self):
        for name in ("dragonToSecond.mp3", "hurt.mp3", "ngm.mp3"):
            path = self.source / "Assets" / name
            original = path.read_bytes()
            for state in ("missing", "empty"):
                with self.subTest(audio=name, state=state):
                    self.staging = self.base / ("candidate-" + name + "-" + state)
                    if state == "missing":
                        path.unlink()  # Only this test's synthetic input in TemporaryDirectory.
                    else:
                        path.write_bytes(b"")
                    try:
                        with self.assertRaisesRegex(package.PackageError, "缺少或为空"):
                            self.build()
                        self.assertFalse(self.staging.exists())
                        for suffix in (".manifest.json", ".README.txt"):
                            self.assertFalse(self.staging.with_name(self.staging.name + suffix).exists())
                    finally:
                        path.write_bytes(original)

    def test_dev_identifiers_refuse_before_creating_candidate(self):
        for encoding in ("utf-8", "utf-16-le"):
            with self.subTest(encoding=encoding):
                self.core.write_bytes(b"MZ" + IDENTIFIERS[0].encode(encoding))
                with self.assertRaisesRegex(package.PackageError, "Dev"):
                    self.build()
                self.assertFalse(self.staging.exists())

    def test_real_release_template_matches_the_packaged_version(self):
        # 模板与根 info.ini 的版本号要和打包脚本的常量一致，否则打包第一步就被拒；合成 INFO 跟着常量走，测不出这一点。
        for relative in ("tools/coop_release_info.ini", "info.ini"):
            with self.subTest(file=relative):
                info = package.read_info(package.ROOT / relative)
                self.assertEqual(info["version"], package.VERSION)

    def test_runtime_trees_without_a_fallback_are_required(self):
        # 运行时按路径直接读的四类散件缺了要拒绝打包，不能产出残缺包再标「已核验」。
        for relative in ("Assets/Bestiary/Bodies", "Assets/Bestiary/Hollow", "Assets/Moonwatch/Models",
                         "Assets/ZombieMode/BossGear", "Assets/Moonwatch/moonwatch_greens.bytes"):
            with self.subTest(missing=relative):
                path = self.source / relative
                hidden = path.with_name(path.name + ".hidden")
                path.rename(hidden)
                try:
                    with self.assertRaises(package.PackageError):
                        self.build()
                    self.assertFalse(self.staging.exists())
                finally:
                    hidden.rename(path)

    def test_wrong_identity_duplicate_name_and_old_workshop_id_refuse(self):
        for path in (self.template, self.root_info):
            for text in (INFO.replace("BossRushCoop", "BossRush"),
                         INFO.replace(package.VERSION, "2.3.6"),
                         INFO + "publishedFileId = 3612465423\n",
                         INFO + "name = BossRushCoop\n"):
                with self.subTest(input=path.name, text=text):
                    path.write_text(text, encoding="utf-8")
                    with self.assertRaises(package.PackageError):
                        self.build()
                    self.assertFalse(self.staging.exists())
                    path.write_text(INFO, encoding="utf-8")

    def test_existing_or_game_or_published_targets_are_never_written(self):
        self.staging.mkdir()
        sentinel = self.staging / "keep.txt"
        sentinel.write_bytes(b"unchanged")
        with self.assertRaises(package.PackageError):
            self.build()
        self.assertEqual(sentinel.read_bytes(), b"unchanged")
        for parent in (self.base / "Mods", self.base / "steamapps", self.base / "old-published"):
            parent.mkdir()
            if parent.name == "old-published":
                (parent / "info.ini").write_text(INFO, encoding="utf-8")
            with self.assertRaises(package.PackageError):
                package.package_release(self.source, self.core, self.entry, parent / "new")
            self.assertFalse((parent / "new").exists())
        other = self.base / "fresh"
        sidecar = other.with_name(other.name + ".manifest.json")
        sidecar.write_bytes(b"old-report")
        with self.assertRaises(package.PackageError):
            package.package_release(self.source, self.core, self.entry, other)
        self.assertEqual(sidecar.read_bytes(), b"old-report")
        self.assertFalse(other.exists())

    def test_bad_manifest_missing_resource_and_disguised_bundle_fail_preflight(self):
        original = self.bundle_manifest.read_bytes()
        for bundles in (self.bundles + ["../outside"], self.bundles + [self.bundles[0]],
                        self.bundles + ["Assets/Items/missing"]):
            with self.subTest(bundles=bundles):
                data = json.loads(original)
                data["bundles"] = bundles
                self.bundle_manifest.write_text(json.dumps(data), encoding="utf-8")
                with self.assertRaises(package.PackageError):
                    self.build()
                self.assertFalse(self.staging.exists())
        self.bundle_manifest.write_bytes(original)
        self.write("Assets/Data/disguised.json", b"UnityFS\x00unlisted")
        with self.assertRaisesRegex(package.PackageError, "bundle"):
            self.build()
        self.assertFalse(self.staging.exists())

    def test_changed_or_extra_output_is_detected(self):
        self.build()
        _, files = package.make_plan(self.source, self.core, self.entry)
        (self.staging / "BossRush.dll").write_bytes(b"MZtampered")
        with self.assertRaises(package.PackageError):
            package.verify_package(self.staging, files)
        (self.staging / "BossRush.dll").write_bytes(self.core.read_bytes())
        (self.staging / "unexpected.cs").write_text("source", encoding="utf-8")
        with self.assertRaises(package.PackageError):
            package.verify_package(self.staging, files)

    def test_copy_corruption_never_receives_success_report(self):
        real_copy = package.shutil.copyfileobj

        def corrupt(source, destination, **kwargs):
            real_copy(source, destination, **kwargs)
            destination.write(b"corrupt")

        with patch.object(package.shutil, "copyfileobj", side_effect=corrupt):
            with self.assertRaises(package.PackageError):
                self.build()
        self.assertFalse(self.staging.with_name(self.staging.name + ".manifest.json").exists())

    def test_dry_run_creates_nothing(self):
        result = self.build(dry_run=True)
        self.assertTrue(result["dry_run"])
        self.assertGreater(result["files"], 0)
        self.assertFalse(self.staging.exists())
        self.assertFalse(self.staging.with_name(self.staging.name + ".manifest.json").exists())

    def test_linked_source_is_rejected_before_reading_outside_tree(self):
        outside = self.base / "outside.json"
        outside.write_bytes(b"controlled-outside-fixture")
        link = self.source / "Assets/Data/link.json"
        try:
            os.symlink(outside, link)
        except OSError as error:
            self.skipTest("当前 Windows 未授予创建测试链接的权限：" + str(error))
        with self.assertRaisesRegex(package.PackageError, "重解析点"):
            self.build()
        self.assertFalse(self.staging.exists())
        self.assertEqual(outside.read_bytes(), b"controlled-outside-fixture")


if __name__ == "__main__":
    unittest.main()
