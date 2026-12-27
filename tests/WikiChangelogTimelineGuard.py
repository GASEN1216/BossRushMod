# -*- coding: utf-8 -*-
"""WikiChangelogTimelineGuard - 版本日志写成时间线认得出来的样子。

背景：
    在线站首页的「最近更新」、更新日志总览的时间线和版本页的前后版导航，日期与要点都直接取自
    WikiContent/{zh,en}/changelog__v*.md（取法在 wiki-site/scripts/changelog-notes.mjs），
    每个大版本的那句话取自 changelog__highlights.md。原文少写一处，站点照常构建，
    只是那一版没有日期、或者名字后面空着一行。

判据（中英各查一遍）：
    1. catalog.tsv 登记的每个版本都有日志，「发布日期 / Release Date」一节里写着
       YYYY-MM-DD，中英日期相同；
    2. 除了日期，至少还有一条改动；
    3. 每个大版本（2.9.x）在更新日志总览里有一句话。
"""
import os
import re
import sys

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CONTENT = os.path.join(REPO_ROOT, "WikiContent")
CATALOG = os.path.join(CONTENT, "catalog.tsv")
LANGS = {"zh": "发布日期", "en": "Release Date"}

VERSION_RE = re.compile(r"^[^\t]+\t(changelog__v(\d+)_(\d+)_\d+)\t", re.M)
HEADING_RE = re.compile(r"^#{2,4}\s+(.+?)\s*$")
BULLET_RE = re.compile(r"^[-*]\s+(.+)$")
DATE_RE = re.compile(r"\d{4}-\d{2}-\d{2}")
SERIES_RE = re.compile(r"^[-*]\s+\*\*(\d+\.\d+)\.x\*\*\s*[:：]\s*\S", re.M)


def read(path):
    with open(path, "r", encoding="utf-8-sig") as fh:
        return fh.read()


def release_of(text, date_heading):
    """日志原文 → (日期或 None, 日期以外的改动条数)"""
    section, date, changes = "", None, 0
    for line in text.splitlines():
        heading = HEADING_RE.match(line)
        if heading:
            section = heading.group(1)
            continue
        bullet = BULLET_RE.match(line)
        if not bullet:
            continue
        if section.lower() == date_heading.lower():
            found = DATE_RE.search(bullet.group(1))
            date = date or (found.group(0) if found else None)
        elif section:
            changes += 1
    return date, changes


def main():
    releases = VERSION_RE.findall(read(CATALOG))
    if not releases:
        print("WikiChangelogTimelineGuard: FAIL - catalog.tsv 里一个版本都没解析到")
        return 1

    problems = []
    summaries = {
        lang: set(SERIES_RE.findall(read(os.path.join(CONTENT, lang, "changelog__highlights.md"))))
        for lang in LANGS
    }
    for entry, major, minor in releases:
        dates = {}
        for lang, date_heading in LANGS.items():
            path = os.path.join(CONTENT, lang, entry + ".md")
            where = "WikiContent/%s/%s.md" % (lang, entry)
            if not os.path.isfile(path):
                problems.append(where + " 不存在")
                continue
            dates[lang], changes = release_of(read(path), date_heading)
            if not dates[lang]:
                problems.append("%s 的「%s」一节没有 YYYY-MM-DD" % (where, date_heading))
            if not changes:
                problems.append(where + " 除了日期没有别的条目，时间线上这一版会空着")
        if len(set(dates.values())) > 1:
            problems.append("%s 中英日期不一样：%s" % (entry, dates))
    for series in sorted({"%s.%s" % (major, minor) for _, major, minor in releases}):
        for lang in LANGS:
            if series not in summaries[lang]:
                problems.append("WikiContent/%s/changelog__highlights.md 缺 %s.x 那一句" % (lang, series))

    if problems:
        print("WikiChangelogTimelineGuard: FAIL - %d 处：" % len(problems))
        for problem in problems[:20]:
            print("  - " + problem)
        return 1
    print("WikiChangelogTimelineGuard: PASS - %d 个版本中英都有日期和改动，每个大版本都有一句话"
          % len(releases))
    return 0


if __name__ == "__main__":
    sys.exit(main())
