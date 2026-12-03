"""convert_help.py の単体テスト。

実行:  python3 -m unittest discover -s rici7Sch/tools/tests -v
(beautifulsoup4 が必要。HelpSource/ の実ファイルを読み込む)
"""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import convert_help as ch  # noqa: E402


class NamingTests(unittest.TestCase):
    def test_class_name_replaces_invalid_characters(self):
        self.assertEqual(ch.class_name("IDH_DDUPLEX"), "IDH_DDUPLEXModel")
        self.assertEqual(ch.class_name("RPCS/idh-how.x"), "IDH_HOW_XModel")
        self.assertEqual(ch.class_name("idh_dcover"), "IDH_DCOVERModel")

    def test_namespace_follows_folders(self):
        self.assertEqual(ch.namespace("IDH_DDUPLEX"), "rici7Sch.Pages.Topics")
        self.assertEqual(ch.namespace("RPCS/IDH_HOW_CREEP"), "rici7Sch.Pages.Topics.RPCS")
        self.assertEqual(ch.namespace("PCL-CS/sub/X"), "rici7Sch.Pages.Topics.PCL_CS.sub")

    def test_topic_url(self):
        self.assertEqual(ch.topic_url("RPCS/IDH_HOW_CREEP"), "~/Topics/RPCS/IDH_HOW_CREEP")
        self.assertEqual(ch.topic_url("IDH_DDUPLEX", "layout"), "~/Topics/IDH_DDUPLEX#layout")


class EscapingTests(unittest.TestCase):
    def test_cs_literal_keeps_japanese_and_escapes_quotes(self):
        self.assertEqual(ch.cs('両面 "A"'), '"両面 \\"A\\""')

    def test_razor_escape_doubles_at_sign(self):
        self.assertEqual(ch.razor_escape("a@b.c @x"), "a@@b.c @@x")

    def test_tkey_collapses_whitespace(self):
        self.assertEqual(ch.tkey("  Print \n\t on  both "), "Print on both")


class ResolveTopicTests(unittest.TestCase):
    def setUp(self):
        ch.warnings.clear()

    def test_relative_link_from_subfolder(self):
        self.assertEqual(ch.resolve_topic("../IDH_DDUPLEX.htm#layout", "RPCS/IDH_HOW_CREEP"),
                         ("IDH_DDUPLEX", "layout"))

    def test_case_is_normalized_to_real_file_name(self):
        self.assertEqual(ch.resolve_topic("rpcs/idh_how_creep.HTM", "IDH_DDUPLEX"),
                         ("RPCS/IDH_HOW_CREEP", ""))

    def test_hhc_path_without_base(self):
        self.assertEqual(ch.resolve_topic("HTMLFILE\\IDH_DDUPLEX.htm".replace("\\", "/"), None),
                         ("IDH_DDUPLEX", ""))

    def test_anchor_only_points_to_same_topic(self):
        self.assertEqual(ch.resolve_topic("#top", "IDH_DDUPLEX"), ("IDH_DDUPLEX", "top"))

    def test_broken_path_is_resolved_by_unique_file_name(self):
        real, _ = ch.resolve_topic("IDH_HOW_AUTHENTICATION.htm", "idh_dadvanced_auth")
        self.assertEqual(real, "PCL_CS/IDH_HOW_AUTHENTICATION")
        self.assertTrue(any("resolved by file name" in w for w in ch.warnings))

    def test_unknown_link_is_reported(self):
        self.assertEqual(ch.resolve_topic("NOPE.htm", "IDH_DDUPLEX"), (None, ""))
        self.assertTrue(any("unresolved" in w for w in ch.warnings))


class TranslationTests(unittest.TestCase):
    def setUp(self):
        self._trans, self._missing = dict(ch.TRANS), dict(ch.MISSING)
        ch.TRANS.clear()
        ch.MISSING.clear()
        ch.TRANS.update({"Duplex": "両面", "Layout": "レイアウト"})

    def tearDown(self):
        ch.TRANS.clear(); ch.TRANS.update(self._trans)
        ch.MISSING.clear(); ch.MISSING.update(self._missing)

    def test_tr_translates_or_records_missing(self):
        self.assertEqual(ch.tr(" Duplex ", "T1"), "両面")
        self.assertEqual(ch.tr("Unknown", "T1"), "Unknown")
        self.assertEqual(ch.MISSING, {"Unknown": "T1"})

    def test_tr_skips_text_without_latin_letters(self):
        self.assertEqual(ch.tr("123 ...", "T1"), "123 ...")
        self.assertEqual(ch.MISSING, {})

    def test_blocks_made_only_of_terms_or_links_are_translated_piecewise(self):
        soup = ch.BeautifulSoup(
            '<div><p><span class="Term-Soft">Duplex</span> / <span class="Term-Soft">Layout</span></p>'
            '<p><a href="x.htm">Layout</a></p><p>Not translated</p></div>', "html.parser")
        ch.translate_blocks(soup, "T1")
        ps = soup.find_all("p")
        self.assertEqual(ps[0].get_text(), "両面 / レイアウト")
        self.assertEqual(ps[1].get_text(), "レイアウト")
        self.assertEqual(list(ch.MISSING), ["Not translated"])


class RealDataTests(unittest.TestCase):
    def test_all_topics_are_indexed_by_lower_case_id(self):
        files = sorted(ch.HTMLDIR.rglob("*.htm"))
        self.assertEqual(len(ch.ALL_TOPICS), len(files))
        for key, real in ch.ALL_TOPICS.items():
            self.assertEqual(key, real.lower())
            self.assertTrue((ch.HTMLDIR / f"{real}.htm").exists(), real)


if __name__ == "__main__":
    unittest.main()
