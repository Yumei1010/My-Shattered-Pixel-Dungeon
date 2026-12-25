"""Exercise Android build metadata checks without a device or signing keys."""
import unittest

from tools.verify import android_apk as apk


SCHEMES = """Verified using v2 scheme (APK Signature Scheme v2): true
Verified using v3 scheme (APK Signature Scheme v3): true
Verified using v3.1 scheme (APK Signature Scheme v3.1): false
Number of signers: 1"""


def badging(identity):
    package, code, name = identity
    return (f"package: name='{package}' versionCode='{code}' versionName='{name}' platformBuildVersionCode='36'\n"
            "native-code: 'arm64-v8a'")


class ApkMetadataTests(unittest.TestCase):
    def test_requires_both_schemes_and_exactly_one_signer(self):
        apk.verify_schemes(SCHEMES)
        v2, v3, minor, count = SCHEMES.splitlines()
        for report in (SCHEMES.replace(v2, ""), SCHEMES.replace(v3, "").replace(minor, minor.replace("false", "true")),
                       SCHEMES.replace(v2, v2.replace("true", "false")), SCHEMES.replace("true", "false"),
                       SCHEMES + "\n" + v3, SCHEMES.replace(count, "Number of signers: 2"),
                       SCHEMES.replace(count, "")):
            with self.subTest(report=report), self.assertRaises(SystemExit):
                apk.verify_schemes(report)

    def test_upgrade_and_preview_are_distinct(self):
        normal = apk.preset_identity()
        for expected, other in [(normal, apk.R11_PREVIEW), (apk.R11_PREVIEW, normal)]:
            valid = badging(expected)
            apk.verify_manifest(valid, expected)
            package, code, name = expected
            for info in (badging(other), badging((package, code, "stale")),
                         badging((package, "0", name)), valid + "\n" + valid.splitlines()[0],
                         valid.replace("versionCode=", "versionCode='0' versionCode="),
                         valid.replace(package, package + ".wrong") + f"\nlabel: package: name='{package}'",
                         valid + "\nnative-code: 'x86_64'", valid + "\nuses-permission: name='android.permission.INTERNET'"):
                with self.subTest(info=info), self.assertRaises(SystemExit):
                    apk.verify_manifest(info, expected)
