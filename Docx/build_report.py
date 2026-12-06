# -*- coding: utf-8 -*-
"""
生成《三国杀（2017 Unity 版）脚本迁移与旧语法优化分析报告》.docx
仅生成文档，不修改任何游戏脚本。
"""
import os
from docx import Document
from docx.shared import Pt, Cm, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_LINE_SPACING
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.enum.section import WD_SECTION
from docx.oxml.ns import qn
from docx.oxml import OxmlElement

OUT_DIR = r"D:\ugame\3kill\3kill_new\Docx"
OUT_PATH = os.path.join(OUT_DIR, "三国杀2017版脚本迁移与旧语法优化分析报告.docx")

CJK = "宋体"
CJK_HEAD = "微软雅黑"
LATIN = "Calibri"
MONO = "Consolas"

NAVY = RGBColor(0x1F, 0x38, 0x64)
BLUE = RGBColor(0x2E, 0x5C, 0x8A)
GRAY = RGBColor(0x59, 0x59, 0x59)
RED = RGBColor(0xB0, 0x1E, 0x1E)
DARK = RGBColor(0x1A, 0x1A, 0x1A)


# --------------------------------------------------------------------------
# 基础工具
# --------------------------------------------------------------------------
def set_run_font(run, latin=LATIN, cjk=CJK, size=None, bold=None, color=None,
                 italic=None):
    run.font.name = latin
    rpr = run._element.get_or_add_rPr()
    rfonts = rpr.find(qn("w:rFonts"))
    if rfonts is None:
        rfonts = OxmlElement("w:rFonts")
        rpr.append(rfonts)
    rfonts.set(qn("w:ascii"), latin)
    rfonts.set(qn("w:hAnsi"), latin)
    rfonts.set(qn("w:eastAsia"), cjk)
    if size is not None:
        run.font.size = Pt(size)
    if bold is not None:
        run.font.bold = bold
    if italic is not None:
        run.font.italic = italic
    if color is not None:
        run.font.color.rgb = color


def style_font(style, latin, cjk, size, bold=False, color=None):
    style.font.name = latin
    style.font.size = Pt(size)
    style.font.bold = bold
    if color is not None:
        style.font.color.rgb = color
    rpr = style.element.get_or_add_rPr()
    rfonts = rpr.find(qn("w:rFonts"))
    if rfonts is None:
        rfonts = OxmlElement("w:rFonts")
        rpr.append(rfonts)
    rfonts.set(qn("w:ascii"), latin)
    rfonts.set(qn("w:hAnsi"), latin)
    rfonts.set(qn("w:eastAsia"), cjk)


def shade(cell_or_par, fill):
    el = cell_or_par
    pr = el.find(qn("w:tcPr")) if el.tag.endswith("}tc") else el.find(qn("w:pPr"))
    if pr is None:
        pr = OxmlElement("w:tcPr" if el.tag.endswith("}tc") else "w:pPr")
        el.append(pr)
    shd = OxmlElement("w:shd")
    shd.set(qn("w:val"), "clear")
    shd.set(qn("w:color"), "auto")
    shd.set(qn("w:fill"), fill)
    pr.append(shd)


def shade_par(par, fill):
    pPr = par._p.get_or_add_pPr()
    shd = OxmlElement("w:shd")
    shd.set(qn("w:val"), "clear")
    shd.set(qn("w:color"), "auto")
    shd.set(qn("w:fill"), fill)
    pPr.append(shd)


def shade_cell(cell, fill):
    tcPr = cell._tc.get_or_add_tcPr()
    shd = OxmlElement("w:shd")
    shd.set(qn("w:val"), "clear")
    shd.set(qn("w:color"), "auto")
    shd.set(qn("w:fill"), fill)
    tcPr.append(shd)


def par_border_bottom(par, color="BFBFBF", sz="6"):
    pPr = par._p.get_or_add_pPr()
    pbdr = OxmlElement("w:pBdr")
    bottom = OxmlElement("w:bottom")
    bottom.set(qn("w:val"), "single")
    bottom.set(qn("w:sz"), sz)
    bottom.set(qn("w:space"), "1")
    bottom.set(qn("w:color"), color)
    pbdr.append(bottom)
    pPr.append(pbdr)


def vcenter_cell(cell):
    tcPr = cell._tc.get_or_add_tcPr()
    va = OxmlElement("w:vAlign")
    va.set(qn("w:val"), "center")
    tcPr.append(va)


def set_keep_next(par):
    pPr = par._p.get_or_add_pPr()
    if pPr.find(qn("w:keepNext")) is None:
        pPr.append(OxmlElement("w:keepNext"))


CM2DXA = 567.0          # 1 cm = 567 twips


def fix_table_grid(table, widths_cm):
    """把列宽真正写进 tblW / tblGrid，否则 Word 与 LibreOffice 都会按均分渲染。"""
    tblPr = table._tbl.tblPr
    for old in tblPr.findall(qn("w:tblW")):
        tblPr.remove(old)
    tblW = OxmlElement("w:tblW")
    tblW.set(qn("w:w"), str(int(round(sum(widths_cm) * CM2DXA))))
    tblW.set(qn("w:type"), "dxa")
    tblPr.append(tblW)

    grid = table._tbl.find(qn("w:tblGrid"))
    if grid is not None:
        for gc in list(grid.findall(qn("w:gridCol"))):
            grid.remove(gc)
        for w in widths_cm:
            gc = OxmlElement("w:gridCol")
            gc.set(qn("w:w"), str(int(round(w * CM2DXA))))
            grid.append(gc)

    for row in table.rows:
        for i, w in enumerate(widths_cm):
            if i < len(row.cells):
                row.cells[i].width = Cm(w)


# --------------------------------------------------------------------------
# 内容构造
# --------------------------------------------------------------------------
class Report:
    def __init__(self):
        self.doc = Document()
        self._setup_styles()
        self._setup_page()
        self.h1_idx = 0

    # ---------- 版式 ----------
    def _setup_page(self):
        s = self.doc.sections[0]
        s.page_width = Cm(21.0)
        s.page_height = Cm(29.7)
        s.top_margin = Cm(2.4)
        s.bottom_margin = Cm(2.2)
        s.left_margin = Cm(2.0)
        s.right_margin = Cm(2.0)
        s.header_distance = Cm(1.2)
        s.footer_distance = Cm(1.1)
        s.different_first_page_header_footer = True

        # 页眉
        hp = s.header.paragraphs[0]
        hp.alignment = WD_ALIGN_PARAGRAPH.RIGHT
        r = hp.add_run("三国杀（2017 Unity 版）脚本迁移与旧语法优化分析报告")
        set_run_font(r, size=8, color=GRAY)
        par_border_bottom(hp)

        # 页脚页码
        fp = s.footer.paragraphs[0]
        fp.alignment = WD_ALIGN_PARAGRAPH.CENTER
        r0 = fp.add_run("— ")
        set_run_font(r0, size=9, color=GRAY)
        run = fp.add_run()
        set_run_font(run, size=9, color=GRAY)
        fld1 = OxmlElement("w:fldChar")
        fld1.set(qn("w:fldCharType"), "begin")
        instr = OxmlElement("w:instrText")
        instr.set(qn("xml:space"), "preserve")
        instr.text = "PAGE"
        fld2 = OxmlElement("w:fldChar")
        fld2.set(qn("w:fldCharType"), "end")
        run._r.append(fld1)
        run._r.append(instr)
        run._r.append(fld2)
        r1 = fp.add_run(" —")
        set_run_font(r1, size=9, color=GRAY)

    def _setup_styles(self):
        st = self.doc.styles["Normal"]
        style_font(st, LATIN, CJK, 10.5, color=DARK)
        pf = st.paragraph_format
        pf.line_spacing_rule = WD_LINE_SPACING.MULTIPLE
        pf.line_spacing = 1.28
        pf.space_before = Pt(0)
        pf.space_after = Pt(5)
        pf.first_line_indent = Cm(0)

        for name, size, color in (("Heading 1", 17, NAVY),
                                  ("Heading 2", 13, BLUE),
                                  ("Heading 3", 11.5, NAVY)):
            h = self.doc.styles[name]
            style_font(h, CJK_HEAD, CJK_HEAD, size, bold=True, color=color)
            h.paragraph_format.space_before = Pt(16 if name == "Heading 1" else 12)
            h.paragraph_format.space_after = Pt(7)
            h.paragraph_format.keep_with_next = True
            h.paragraph_format.line_spacing = 1.15

    # ---------- 段落 ----------
    def h1(self, text, page_break=True):
        if page_break:
            self.doc.add_page_break()
        p = self.doc.add_heading(text, level=1)
        for r in p.runs:
            set_run_font(r, cjk=CJK_HEAD, size=17, bold=True, color=NAVY)
        par_border_bottom(p, "1F3864", "8")
        return p

    def h1_first(self, text):
        p = self.doc.add_heading(text, level=1)
        for r in p.runs:
            set_run_font(r, cjk=CJK_HEAD, size=17, bold=True, color=NAVY)
        par_border_bottom(p, "1F3864", "8")
        return p

    def h2(self, text):
        p = self.doc.add_heading(text, level=2)
        for r in p.runs:
            set_run_font(r, cjk=CJK_HEAD, size=13, bold=True, color=BLUE)
        return p

    def h3(self, text):
        p = self.doc.add_heading(text, level=3)
        for r in p.runs:
            set_run_font(r, cjk=CJK_HEAD, size=11.5, bold=True, color=NAVY)
        return p

    def p(self, text, size=10.5, color=DARK, bold=False, indent=0.0,
          space_after=5, align=None, italic=False):
        par = self.doc.add_paragraph()
        if indent:
            par.paragraph_format.left_indent = Cm(indent)
        par.paragraph_format.space_after = Pt(space_after)
        if align:
            par.alignment = align
        r = par.add_run(text)
        set_run_font(r, size=size, color=color, bold=bold, italic=italic)
        return par

    def bullet(self, text, level=0, size=10.5):
        par = self.doc.add_paragraph()
        par.paragraph_format.left_indent = Cm(0.75 + 0.6 * level)
        par.paragraph_format.first_line_indent = Cm(-0.42)
        par.paragraph_format.space_after = Pt(2.5)
        mark = "▪ " if level == 0 else "– "
        r = par.add_run(mark + text)
        set_run_font(r, size=size)
        return par

    def num(self, idx, text, size=10.5):
        par = self.doc.add_paragraph()
        par.paragraph_format.left_indent = Cm(0.85)
        par.paragraph_format.first_line_indent = Cm(-0.85)
        par.paragraph_format.space_after = Pt(2.5)
        r = par.add_run("%s. " % idx)
        set_run_font(r, size=size, bold=True, color=BLUE)
        r2 = par.add_run(text)
        set_run_font(r2, size=size)
        return par

    def code(self, text, size=8.2, fill="F3F4F6"):
        par = self.doc.add_paragraph()
        par.paragraph_format.left_indent = Cm(0.5)
        par.paragraph_format.space_before = Pt(3)
        par.paragraph_format.space_after = Pt(6)
        par.paragraph_format.line_spacing = 1.05
        par.paragraph_format.keep_together = True
        shade_par(par, fill)
        lines = text.strip("\n").split("\n")
        for i, line in enumerate(lines):
            r = par.add_run(line)
            set_run_font(r, latin=MONO, cjk=CJK, size=size, color=RGBColor(0x1F, 0x2A, 0x37))
            if i != len(lines) - 1:
                br = par.add_run()
                br.add_break()
                set_run_font(br, latin=MONO, cjk=CJK, size=size)
        return par

    def caption(self, text):
        par = self.doc.add_paragraph()
        par.alignment = WD_ALIGN_PARAGRAPH.LEFT
        par.paragraph_format.space_before = Pt(9)
        par.paragraph_format.space_after = Pt(3)
        par.paragraph_format.left_indent = Cm(0.05)
        r = par.add_run(text)
        set_run_font(r, size=8.5, color=GRAY)
        set_keep_next(par)
        return par

    def table(self, headers, rows, widths, font_size=8.6, header_fill="DCE6F1",
              zebra="F7F9FC", level_col=None):
        t = self.doc.add_table(rows=1, cols=len(headers))
        t.style = "Table Grid"
        t.alignment = WD_TABLE_ALIGNMENT.CENTER
        t.autofit = False
        tblPr = t._tbl.tblPr
        layout = OxmlElement("w:tblLayout")
        layout.set(qn("w:type"), "fixed")
        tblPr.append(layout)
        # 单元格边距紧凑
        mar = OxmlElement("w:tblCellMar")
        for side in ("top", "left", "bottom", "right"):
            e = OxmlElement("w:%s" % side)
            e.set(qn("w:w"), "70" if side in ("left", "right") else "20")
            e.set(qn("w:type"), "dxa")
            mar.append(e)
        tblPr.append(mar)

        hdr = t.rows[0]
        for i, h in enumerate(headers):
            cell = hdr.cells[i]
            cell.text = ""
            par = cell.paragraphs[0]
            par.alignment = WD_ALIGN_PARAGRAPH.CENTER
            par.paragraph_format.space_before = Pt(1)
            par.paragraph_format.space_after = Pt(1)
            par.paragraph_format.line_spacing = 1.0
            r = par.add_run(h)
            set_run_font(r, cjk=CJK_HEAD, size=font_size, bold=True, color=NAVY)
            shade_cell(cell, header_fill)
            vcenter_cell(cell)

        trPr = hdr._tr.get_or_add_trPr()
        cantsplit = OxmlElement("w:cantSplit")
        cantsplit.set(qn("w:val"), "true")
        trPr.append(cantsplit)
        th = OxmlElement("w:tblHeader")
        th.set(qn("w:val"), "true")
        trPr.append(th)

        for ri, row in enumerate(rows):
            cells = t.add_row().cells
            for ci, val in enumerate(row):
                cell = cells[ci]
                cell.text = ""
                par = cell.paragraphs[0]
                par.paragraph_format.space_before = Pt(1)
                par.paragraph_format.space_after = Pt(1)
                par.paragraph_format.line_spacing = 1.08
                txt = str(val)
                r = par.add_run(txt)
                color = DARK
                bold = False
                if level_col is not None and ci == level_col:
                    par.alignment = WD_ALIGN_PARAGRAPH.CENTER
                    if txt.upper().startswith("P0"):
                        color, bold = RED, True
                    elif txt.upper().startswith("P1"):
                        color, bold = RGBColor(0xB4, 0x5F, 0x06), False
                if ci in (0, 1) and level_col is not None and ci != level_col:
                    par.alignment = WD_ALIGN_PARAGRAPH.CENTER
                set_run_font(r, size=font_size, color=color, bold=bold)
                if zebra and ri % 2 == 1:
                    shade_cell(cell, zebra)
                vcenter_cell(cell)

        fix_table_grid(t, widths)
        # 表格后空隙
        self.p("", space_after=2, size=5)
        return t

    # ---------- 保存 ----------
    def save(self, path):
        self.doc.save(path)


# --------------------------------------------------------------------------
# 文档内容
# --------------------------------------------------------------------------
def build():
    r = Report()
    doc = r.doc

    # ======================= 封面 =======================
    for _ in range(3):
        r.p("", size=11)

    par = doc.add_paragraph()
    par.alignment = WD_ALIGN_PARAGRAPH.CENTER
    run = par.add_run("三国杀（2017 Unity 版）")
    set_run_font(run, cjk=CJK_HEAD, size=26, bold=True, color=NAVY)

    par = doc.add_paragraph()
    par.alignment = WD_ALIGN_PARAGRAPH.CENTER
    run = par.add_run("脚本迁移与旧语法优化分析报告")
    set_run_font(run, cjk=CJK_HEAD, size=26, bold=True, color=NAVY)

    par = doc.add_paragraph()
    par.alignment = WD_ALIGN_PARAGRAPH.CENTER
    par.paragraph_format.space_before = Pt(10)
    run = par.add_run("Migration & Legacy-Syntax Review of 12 C# Scripts")
    set_run_font(run, latin="Segoe UI", size=11, color=GRAY, italic=True)

    r.p("", size=12)
    line = doc.add_paragraph()
    line.alignment = WD_ALIGN_PARAGRAPH.CENTER
    run = line.add_run("— 代码现状梳理 · 过时写法定位 · 渐进式改造建议 —")
    set_run_font(run, size=10.5, color=BLUE)

    for _ in range(4):
        r.p("", size=11)

    meta = [
        ("分 析 对 象", "Assets/Scripts 下全部脚本（12 个 .cs，2684 行）"),
        ("源 工 程", "2017 年版 Unity 制作的三国杀原型（单机 1v1）"),
        ("目 标 工 程", "3kill_new —— Unity 2022.3.62f2c1"),
        ("文 档 性 质", "只读分析报告，本报告不包含任何脚本改动"),
        ("版 本", "v1.0"),
        ("编 制 日 期", "2026-10-20"),
    ]
    t = doc.add_table(rows=0, cols=2)
    t.autofit = False
    t.alignment = WD_TABLE_ALIGNMENT.CENTER
    layout = OxmlElement("w:tblLayout")
    layout.set(qn("w:type"), "fixed")
    t._tbl.tblPr.append(layout)
    for k, v in meta:
        cells = t.add_row().cells
        cells[0].width = Cm(4.2)
        cells[1].width = Cm(10.8)
        p0 = cells[0].paragraphs[0]
        p0.alignment = WD_ALIGN_PARAGRAPH.RIGHT
        p0.paragraph_format.space_after = Pt(3)
        rr = p0.add_run(k)
        set_run_font(rr, cjk=CJK_HEAD, size=9.5, bold=True, color=GRAY)
        p1 = cells[1].paragraphs[0]
        p1.paragraph_format.space_after = Pt(3)
        p1.paragraph_format.left_indent = Cm(0.4)
        rr = p1.add_run(v)
        set_run_font(rr, size=9.5, color=DARK)
        vcenter_cell(cells[0])
        vcenter_cell(cells[1])
    fix_table_grid(t, [4.2, 10.8])

    r.p("", size=10)
    par = doc.add_paragraph()
    par.alignment = WD_ALIGN_PARAGRAPH.CENTER
    run = par.add_run("本文档依据工程实际代码逐行核对编写，所引行号均以当前 Assets/Scripts 版本为准。")
    set_run_font(run, size=8.5, color=GRAY, italic=True)

    # ======================= 目录 =======================
    r.doc.add_page_break()
    par = doc.add_paragraph()
    run = par.add_run("目　录")
    set_run_font(run, cjk=CJK_HEAD, size=18, bold=True, color=NAVY)
    par_border_bottom(par, "1F3864", "8")
    r.p("", size=6)

    toc = [
        ("一", "分析范围与结论摘要", "3"),
        ("二", "项目现状核对：实测到的 9 项事实", "5"),
        ("三", "脚本职责与调用关系分析", "8"),
        ("四", "旧版语法与过时 API 逐项优化建议", "12"),
        ("", "4.1  P0 阻断级：不修则无法编译或一启动即报错", "12"),
        ("", "4.2  P1 属于「过时用法」而非「过时类型」的 8 类写法", "13"),
        ("", "4.3  P2 C# 语法与工程规范现代化对照表", "17"),
        ("", "4.4  P3 结构层面的准备建议（本轮不落地）", "21"),
        ("五", "逐文件问题清单（125 条）", "23"),
        ("六", "建议的改造顺序：四步渐进路线", "34"),
        ("七", "附录 A　关键代码替换示例", "36"),
        ("八", "附录 B　上线前自检清单", "40"),
    ]
    for num, title, _pg in toc:
        par = doc.add_paragraph()
        par.paragraph_format.space_after = Pt(3)
        par.paragraph_format.left_indent = Cm(0.3 if not num else 0.0)
        if num:
            rr = par.add_run("%s、　" % num)
            set_run_font(rr, cjk=CJK_HEAD, size=11, bold=True, color=NAVY)
        rr = par.add_run(title)
        set_run_font(rr, cjk=CJK_HEAD if num else CJK, size=11 if num else 10,
                     bold=bool(num), color=DARK if num else RGBColor(0x33, 0x33, 0x33))

    r.p("", size=8)
    note = doc.add_paragraph()
    note.paragraph_format.left_indent = Cm(0.3)
    rr = note.add_run("说明：本文档不使用 Word 域目录，目录条目不带页码；可用导航窗格按一至三级标题跳转，与正文完全对应。")
    set_run_font(rr, size=8.5, color=GRAY, italic=True)

    # ======================= 一 =======================
    r.h1("一、分析范围与结论摘要")

    r.h2("1.1 分析对象")
    r.p("本次分析覆盖工作目录 Assets/Scripts 下的全部脚本：共 12 个 C# 文件、2684 行代码。"
        "这批脚本来自 2017 年版 Unity 制作的三国杀单机原型，被整体复制进 Unity 2022.3.62f2c1 工程。"
        "按功能可分为四层：数据层（GeneralThiaData）、流程层（GameController）、表现层"
        "（CardController、CardButton、ChouEnemyCard、ChouEnemyCardButton、CardUIDisPlay、SetGrid、AudioController）、"
        "交互与 AI 层（PlayerController、EnemyAI），另有 1 个纯枚举定义文件（EnumType）。")

    r.table(
        ["#", "文件", "行数", "分层", "一句话职责"],
        [
            ["1", "GeneralThiaData.cs", "727", "数据", "单方（玩家/敌人）的全部运行时状态与出牌结算，事实上的上帝类"],
            ["2", "EnemyAI.cs", "588", "交互/AI", "敌方出牌决策与「牌是否生效」的轮询结算"],
            ["3", "PlayerController.cs", "348", "交互", "玩家侧 UI 文案、手牌可点性、敌方出牌的接收方"],
            ["4", "GameController.cs", "313", "流程", "回合状态机、双方计时器、发牌入口、单例宿主"],
            ["5", "CardController.cs", "147", "表现", "牌堆构造/洗牌/实例化/移动动画"],
            ["6", "CardUIDisPlay.cs", "142", "表现", "卡牌悬停说明气泡与文案表"],
            ["7", "ChouEnemyCard.cs", "119", "表现", "「抽敌人牌」面板的手牌与装备区刷新"],
            ["8", "ChouEnemyCardButton.cs", "110", "表现", "「抽敌人牌」面板中单张牌的点击处理"],
            ["9", "AudioController.cs", "64", "表现", "语音/音效按名字播放（男/女声两套）"],
            ["10", "EnumType.cs", "54", "数据", "5 个枚举：出牌状态、阵营、卡牌 ID、装备 ID、装备槽"],
            ["11", "CardButton.cs", "38", "表现", "手牌被选中时上抬 30 像素与 DOTween 联动"],
            ["12", "SetGrid.cs", "34", "表现", "手牌 Grid 的间距自适应（≥6 张时叠压）"],
            ["", "合计", "2684", "", "12 个文件"],
        ],
        [0.9, 4.3, 1.4, 1.9, 8.5],
        level_col=None,
    )
    r.caption("表 1-1　脚本清单与分层（行数为实际统计，不含 .meta）")

    r.h2("1.2 结论摘要")
    r.p("先说结论：这批脚本并没有使用 2017 年之后被删除的语法——没有 GUIText/NGUI、没有 "
        "Application.LoadLevel、没有 WWW、也没有 Unity 5 就已移除的 rigidbody/camera 简写属性。"
        "界面从一开始就是 uGUI（Canvas/Image/Text/Toggle/Slider），这些类型在 2022.3 里依然有效。")
    r.p("真正让它「跑不起来」和「看起来过时」的是另外三件事：")

    r.bullet("依赖缺口。4 个文件声明了 using DG.Tweening;，但工程里没有 DOTween；"
             "而 GeneralThiaData.cs 用了 DOMove/DOLocalMove 却连 using 都没写。这是唯一的编译级阻断。")
    r.bullet("配置缺口。代码依赖 \"Player\"/\"Enemy\" 两个 Tag 与一批按名字查找的 UI 节点，"
             "而新工程的 TagManager 是空的、SampleScene 里也没有挂载任何一个脚本。")
    r.bullet("写法过时。大量 GameObject.Find、每帧轮询 Toggle.isOn、yield return 0、"
             "public 字段满天飞、用字符串当卡牌 ID、一个方法 250 行 switch——这些在 2017 年就是坏味道，"
             "在 2022 年只是更贵。")

    r.table(
        ["级别", "含义", "条目数", "处理建议"],
        [
            ["P0 阻断", "编译失败，或运行第一秒就抛异常", "4 类 / 7 处", "必须最先修，工作量约 0.5 天"],
            ["P1 高", "确定性 Bug、每帧性能热点、成片重复代码", "60", "第二批，约 3–5 天"],
            ["P2 中", "不符合 Unity 2022 / C# 9 推荐写法", "37", "随改随做，约 3 天"],
            ["P3 低", "命名、拼写、注释、风格", "21", "顺手改，约 1 天"],
            ["合计", "", "125", "—"],
        ],
        [2.2, 7.0, 2.6, 5.2],
        level_col=0,
    )
    r.caption("表 1-2　问题分级与数量（详细条目见第五章，逐条带行号）")

    r.p("需要强调的一点：本报告只做分析，不修改任何脚本。第四章给的是「怎么改」，"
        "第五章给的是「改哪里」，附录 A 给的是可以直接抄的替换片段。是否分批落地、"
        "是否保持原有行为不变，由项目进度决定。")

    # ======================= 二 =======================
    r.h1("二、项目现状核对：实测到的 9 项事实")

    r.p("在提建议之前，先把这个工程当前的真实状态列清楚。以下每一条都来自对工程文件的实际读取，"
        "不是推测。这些事实决定了「哪些问题必须立刻修」、「哪些问题可以暂缓」。")

    r.table(
        ["#", "检查项", "实测结果", "对本次迁移的影响"],
        [
            ["1", "目标 Unity 版本",
             "2022.3.62f2c1（ProjectSettings/ProjectVersion.txt）",
             "以 2022.3 LTS 的 API 与推荐写法为基准"],
            ["2", "脚本编译配置",
             ".NET Standard 2.1（apiCompatibilityLevel: 6），C# 9",
             "可用 switch 表达式、模式匹配、目标类型 new、??=；"
             "record / init 需补 IsExternalInit 垫片"],
            ["3", "输入系统",
             "Legacy Input Manager（activeInputHandler: 0），未安装 Input System 包",
             "Input.GetKeyDown / Input.mousePosition 仍可编译运行，但写法应改"],
            ["4", "色彩空间",
             "Linear（m_ActiveColorSpace: 1）",
             "new Color(255,255,255,255) 这类写法语义错误，必须换成 Color.white"],
            ["5", "第三方插件",
             "全工程未发现 DOTween：无 .dll、无 asmdef、无插件目录",
             "4 个文件编译失败（P0，见 4.1）"],
            ["6", "场景脚本挂载",
             "SampleScene.unity 中没有任何本工程 MonoBehaviour 的引用",
             "场景尚未接线，运行时全部脚本都不会被实例化"],
            ["7", "Tag 定义",
             "TagManager.asset 的 tags 为空数组；场景内 23 个物体全为 Untagged",
             "FindGameObjectWithTag(\"Player\") 会抛 UnityException（P0）"],
            ["8", "预制体序列化格式",
             "Assets/Prefabs 下仍为 2017 旧格式：serializedVersion: 5、"
             "m_PrefabParentObject/m_PrefabInternal，UnityEvent 用 m_TypeName 记录 "
             "UnityEngine.UI, Version=1.0.0.0",
             "2022.3 导入时会自动升级为 2018.3+ 的嵌套预制体格式，"
             "升级后需人工回归：Image 引用、按钮事件绑定是否丢失"],
            ["9", "资源覆盖度",
             "12 名武将立绘与语音齐全；24 张卡牌图与音效齐全；另有 乐不思蜀 / 桃园结义 / "
             "五谷丰登 / SOS / Win 等尚未被代码使用的音频",
             "资源层基本够用，缺口在代码不在美术"],
        ],
        [0.8, 3.0, 7.6, 5.6],
    )
    r.caption("表 2-1　工程现状实测（关键项）")

    r.h2("2.1 关于「2017 → 2022」究竟变了什么")
    r.p("为了避免把精力花在错误的地方，这里把与本工程真正相关的版本差异单独列出来。"
        "其它几十项 2017 到 2022 的 API 变化在这 12 个文件里都没有出现。")

    r.bullet("预制体系统（2018.3）。这是最大的一次结构性变更：从「预制体是一份整体快照」变成"
             "「预制体可以嵌套、可以有变体」。本工程的 22 个预制体还是旧格式，2022 打开时会自动升级。"
             "升级本身不报错，但旧格式里用 m_TypeName 字符串记录的 UnityEvent 类型名是最容易出问题的地方——"
             "必须在升级后逐个点开预制体确认按钮/开关的事件绑定还在。")
    r.bullet("查找类 API（2022.2）。Object.FindObjectOfType / FindObjectsOfType 在这一版被标记为 Obsolete，"
             "替代品是 FindFirstObjectByType / FindAnyObjectByType / FindObjectsByType。本工程没有用到它们，"
             "但后续重构时不要顺手写回旧名字。注意 GameObject.Find / FindGameObjectWithTag 并没有废弃，"
             "它们只是慢——这是性能问题，不是兼容性问题。")
    r.bullet("Text 组件。UnityEngine.UI.Text 没有被标记 Obsolete，2022.3 里完全可用；"
             "但官方已把它归为 Legacy，新的 UI 文本应使用 TextMeshPro（本工程已内置 com.unity.textmeshpro 3.0.7）。"
             "是否现在替换是产品决策，不是兼容性问题——本报告把它列为 P2 而非 P0。")
    r.bullet("协程的替代方案。Unity 的 awaitable 写法（Awaitable）要到 2023.1 才有；2022.3 要么继续用协程，"
             "要么引入第三方 UniTask。本报告不建议在迁移期引入 UniTask，先把协程写规范（yield return null 而不是 0）即可。")
    r.bullet("C# 语言版本。2022.3 使用 C# 9。这意味着 switch 表达式、属性模式、目标类型 new、??=、"
             "静态局部函数都可以用；但 record 与 init 访问器需要自己补一个 IsExternalInit 类型，"
             "否则编译报 CS0518。建议先用「只读自动属性 + 构造函数」达到同样效果，零依赖。")

    r.h2("2.2 命名不一致：三套 ID 在打架")
    r.p("这是最容易在后续开发中反复踩坑的一类问题。同一个概念在三处有不同拼写，"
        "而代码靠字符串相等来串联它们，任何一处改动都会静默失效（不报错，只是功能不生效）。")

    r.table(
        ["概念", "代码里的字符串", "EnumType.cs 中的枚举名", "美术/音频资源名", "问题"],
        [
            ["顺手牵羊", "ShunShouQianYang", "ShunShouQianYan", "ShunShouQianYang.ogg",
             "枚举名少一个 g，一旦被启用就会全部对不上"],
            ["无中生有", "WuZhongShengYou", "WuZhongShengYou", "WuZongShengYou.png",
             "图片文件名少一个 h（预制体名是对的）"],
            ["白银狮子", "BaiYinShiZi", "BaiYinShiZi", "白银狮子.png + BaiYinShiZi.png",
             "中文名与拼音名两套并存"],
            ["+1 马 / -1 马", "JiaMa / JianMa", "JiaMa / JianMa", "的卢.png / 紫骍.png",
             "装备槽叫 JiaMa/JianMa，但马匹本身是「的卢/紫骍」，语义层级混淆"],
            ["过河拆桥", "GuoHeChaiQiao", "GuoHeChaiQiao", "GuoHeChaiQiao.png", "一致"],
        ],
        [2.2, 3.2, 3.6, 4.2, 3.8],
    )
    r.caption("表 2-2　同一卡牌概念在三处的命名差异")

    r.p("建议：一旦决定引入卡牌 ID 体系（见 4.3），就把「ID → 名称 → 美术 → 音频」收进一张数据表，"
        "让拼写错误在编辑器里一眼可见，而不是等到运行时静音才发现。")

    # ======================= 三 =======================
    r.h1("三、脚本职责与调用关系分析")

    r.h2("3.1 分层与依赖方向")
    r.p("这 12 个脚本名义上有 Controller / Data / AI 之分，实际调用关系是「互相持有、双向依赖」。"
        "下图按依赖方向排列（箭头表示「知道对方存在」）：")

    r.code("""
                    ┌──────────────────────┐
                    │    GameController    │  单例 · 回合状态机 · 计时器
                    └───────┬──────┬───────┘
            持有并直接写状态 │      │ 持有
                    ┌───────▼──┐ ┌─▼────────────┐
                    │Player-   │ │   EnemyAI    │
                    │Controller│─┼─────────────▶│  敌方出牌决策 + 生效轮询
                    └───┬──────┘ │  (反向也要)  │
                        │        └──────┬───────┘
                    ┌───▼───────────────▼───┐
                    │    GeneralThiaData    │  上帝类：血量/状态/手牌/装备/结算
                    │  （玩家、敌人各挂一份）│
                    └───┬────────┬──────────┘
                        │        │
              ┌─────────▼──┐  ┌──▼─────────────┐
              │CardController│ │ AudioController│
              └──────┬──────┘  └────────────────┘
                     │ 实例化
        ┌────────────▼────────────┬──────────────┐
        │      CardButton         │ CardUIDisPlay│
        │（手牌上抬 / Toggle 联动）│（悬停说明）  │
        └─────────────────────────┴──────────────┘
                     ▲
        ┌────────────┴─────────────┐
        │ ChouEnemyCard / ...Button│（抽敌人牌面板）
        └──────────────────────────┘
""")

    r.p("这张图的三个问题，比任何单点写法都更值得优先处理：")
    r.num("1", "循环依赖：PlayerController 持有 EnemyAI，EnemyAI 又持有 PlayerController，"
               "两边都在 Awake 里用 FindGameObjectWithTag 互相抓。任何一个脚本的初始化顺序一变，"
               "另一个就拿不到引用。正确方向是让双方只依赖 GeneralThiaData 和 GameController。")
    r.num("2", "跨对象直接改状态：External 代码里到处是 playerController.thisData.chuPaiState = ...、"
               "enemyAI.thisData.isJiu = ...、GameController.Instance.playerNeedTimer = ...。"
               "共有 60 余处跨脚本字段写入。这意味着任何一个状态出错，都无法通过「谁改的」来定位。")
    r.num("3", "上帝类：GeneralThiaData 有 727 行、30 多个 public 字段，同时承担「存档数据」「回合状态」"
               "「出牌结算」「动画播放」「UI 查找」五种职责。它同时被其它 8 个脚本引用，改动风险最高——"
               "这也是为什么本报告建议「先不改它，先改调用它的地方」。")

    r.h2("3.2 一次出牌的完整调用链")
    r.p("把「玩家对敌人使用一张【杀】」从点击到结算走一遍，可以清楚看到各脚本的分工，"
        "也能看出为什么「牌是否生效」要靠每帧轮询。")

    r.table(
        ["步骤", "触发者", "执行内容", "涉及脚本"],
        [
            ["1", "玩家点击手牌", "Toggle.isOn 变为 true，CardButton.Sel_toggle(true) 被调用，"
                                  "手牌 DOAnchorPos 上抬 30px，把自身记到 currrentClickCardGo",
             "CardButton"],
            ["2", "玩家点击「出牌」按钮", "GameController.PlayerOutCard() 判断状态为 MayChuPai，"
                                          "调 thisData.OutCrad(currrentClickCardGo)",
             "GameController"],
            ["3", "OutCrad 遍历手牌", "找到同名且 isOn 的牌，播语音、把 Toggle.graphic 置空、"
                                      "真正打出 DOTween 移动动画",
             "GeneralThiaData"],
            ["4", "协程 FunctionCard", "yield return 0 等一帧后进 switch，case \"Sha\" 调 "
                                        "enemyAI.PlayerPlayCard(\"Sha\", 1)",
             "GeneralThiaData"],
            ["5", "PlayerPlayCard", "先 ReceiveCardPlay(\"Shan\") 让敌人「需要出闪」，"
                                    "若敌人没闪则直接 thisData.Hit(damage)",
             "EnemyAI"],
            ["6", "ReceiveCardPlay", "把 currentNeedOutCardName 设为 \"Shan\"，状态设为 NeedOutPai，"
                                      "并立刻 OutCrad 那张闪（找得到就打，找不到就记 isNeedOutCard=false）",
             "EnemyAI"],
            ["7", "下一帧 Update", "EnemyAI.EnemyOutCardIsTaKeEffect() 检查 playerController.isEnemyOutSha，"
                                   "发现「玩家出了杀且没被闪」→ 结算扣血",
             "EnemyAI"],
            ["8", "扣血后", "GeneralThiaData.Hit → currentHP -= damage，播 Hit 音效。"
                            "没有任何死亡判定",
             "GeneralThiaData / AudioController"],
        ],
        [1.0, 3.4, 9.2, 3.4],
    )
    r.caption("表 3-1　一次【杀】的调用链（第 4、7 步是「每帧轮询」写法的根源）")

    r.p("关键观察：第 4 步用协程「等一帧」来让动画和逻辑错开，第 7 步用每帧轮询来「发现」结果。"
        "两者合起来意味着——结算时机不由代码显式控制，而由帧序决定。这就是为什么后面会看到"
        "「决斗中出杀被结算两次」「同一张牌被重复打出」这类难以复现的 Bug。")

    # ======================= 四 =======================
    r.h1("四、旧版语法与过时 API 逐项优化建议")

    r.p("本章按「必须修 → 应修 → 可修 → 暂缓」四档组织。每一档先给判断标准，再给具体条目，"
        "每条都注明「本工程出现在哪」，便于按图索骥。")

    # ---- 4.1 ----
    r.h2("4.1 P0 阻断级：不修则无法编译或一启动即报错")

    r.h3("P0-1　DOTween 未导入，4 个文件编译失败")
    r.p("受影响文件与行：")
    r.bullet("CardButton.cs:5、CardController.cs:5、ChouEnemyCardButton.cs:5 —— 都写了 using DG.Tweening;")
    r.bullet("GeneralThiaData.cs:253、261、358、381 —— 调用了 DOMove / DOLocalMove，"
             "但文件头只有 System.Collections、System.Collections.Generic、UnityEngine、UnityEngine.UI 四个 using，"
             "缺少 using DG.Tweening;。")
    r.p("后果：前三个文件报 CS0246（找不到类型或命名空间名 DG）；GeneralThiaData 即使装了 DOTween 仍会报 "
        "CS1061（Transform 不包含 DOMove 的定义），因为扩展方法必须引入命名空间才可见。")
    r.p("建议：")
    r.bullet("短期（推荐）：从 Unity Asset Store 或 DOTween 官网导入 DOTween Free 到 Assets/Plugins/Demigiant，"
             "并在 GeneralThiaData.cs 补 using DG.Tweening;。注意 DOTween 首次导入后需要在 "
             "Tools ▸ Demigiant ▸ DOTween Utility Panel 里点 Setup。")
    r.bullet("中期：如果不想引入第三方，UI 位移完全可以用协程 + Mathf.Lerp/Vector2.Lerp 实现，"
             "本工程用到的只是「A 点到 B 点 0.3~0.5 秒缓动」，DOTween 的价值主要体现在链式 API 与缓动曲线。"
             "但要替换 4 个文件里 8 处调用 + SetAutoKill/DOPlayBackwards 的语义，工作量比导入插件大。")
    r.bullet("无论哪种选择，都建议把 DOTween 的调用收进一个 UiTween 静态门面（MoveTo/Back/Shake），"
             "这样将来换实现只改一处。")

    r.h3("P0-2　Player / Enemy 两个 Tag 未定义")
    r.p("代码共有 9 处依赖这两个 Tag：")
    r.table(
        ["文件", "行号", "调用"],
        [
            ["CardButton.cs", "13", "GameObject.FindGameObjectWithTag(\"Player\").GetComponent<GeneralThiaData>()"],
            ["ChouEnemyCard.cs", "19", "FindGameObjectWithTag(\"Enemy\").GetComponent<GeneralThiaData>()"],
            ["ChouEnemyCardButton.cs", "19", "FindGameObjectWithTag(\"Enemy\").GetComponent<GeneralThiaData>()"],
            ["GameController.cs", "39 – 40", "FindGameObjectWithTag(\"Player\") / (\"Enemy\")"],
            ["GeneralThiaData.cs", "49 – 50", "FindGameObjectWithTag(\"Enemy\") / (\"Player\")"],
            ["EnemyAI.cs", "15", "FindGameObjectWithTag(\"Player\").GetComponent<PlayerController>()"],
            ["PlayerController.cs", "23", "FindGameObjectWithTag(\"Enemy\").GetComponent<EnemyAI>()"],
        ],
        [4.4, 2.4, 10.2],
    )
    r.caption("表 4-1　依赖 Player/Enemy Tag 的 9 处调用")
    r.p("后果：TagManager.asset 的 tags 数组为空，FindGameObjectWithTag 会抛 "
        "UnityException: Tag: Player is not defined，而不是返回 null。而且它抛出点在 Awake/Start，"
        "一个异常就会中断该组件后续的所有初始化，表现为「界面在，但什么都不响应」。")
    r.p("建议（二选一，建议选后者）：")
    r.bullet("配置法：Project Settings ▸ Tags and Layers 里添加 Player、Enemy，再给场景里两个角色物体打上标签。"
             "改动最小，但保留了「按字符串在场景里找人」的脆弱性。")
    r.bullet("引用法（推荐）：在 GameController 上用 [SerializeField] 挂上 PlayerController / EnemyAI / "
             "GeneralThiaData 引用，由它在 Awake 里注入给需要的组件。这样连 Tag 都不需要，"
             "改名、换层级都不会崩。若必须运行时查找，用 FindFirstObjectByType<T>() 也比按 Tag 找更稳。")

    r.h3("P0-3　场景里没有挂载任何脚本")
    r.p("SampleScene.unity 里有 Canvas、EventSystem、playerUI、enemyUI、Cardlist 等节点，但 "
        "m_Script 引用只有 UnityEngine.UI 的内置组件（Image/Text/Button/GridLayoutGroup 等），"
        "12 个游戏脚本一个都没有被挂上。")
    r.p("这意味着当前工程「能编译通过就谢天谢地，运行起来是一个静态界面」。迁移的下一步不是改代码，"
        "而是先把这个场景按原工程的层级重搭一遍：谁挂 GeneralThiaData、谁挂 PlayerController、"
        "Cardlist 下面的格子谁来生成。建议在动手改代码前，先把这件事做完并截图存档——"
        "否则一旦重构，就没有「原来的正确表现」可以对照了。")

    r.h3("P0-4　（合并项）GeneralThiaData 缺 using")
    r.p("已并入 P0-1 说明。单独强调是因为它最容易被忽略：装了 DOTween 之后，"
        "另外三个文件立刻恢复正常，只有 GeneralThiaData 继续报错，而报错信息（CS1061）看起来像"
        "「DOTween 没装好」，很容易误判。")

    # ---- 4.2 ----
    r.h2("4.2 P1 属于「过时用法」而非「过时类型」的 8 类写法")

    r.p("这一节是本报告的核心。很多人在问「2017 的语法在 2022 还能不能用」，答案往往是「能，但不该这么用」。"
        "下面 8 类写法全部属于这种情况：编译器接受，运行结果也对，但代价是性能、可维护性或可预测性。")

    r.h3("P1-① 每帧调用 GameObject.Find（本工程最严重的性能问题）")
    r.p("GeneralThiaData.Update() 每帧调用 GetThisEquipGo()，而后者内部对每个装备槽都做两次 "
        "GameObject.Find：先 Find(\"PlayerWeapon\") 拿父节点，再判断 childCount。"
        "4 个槽 × 2 个角色 × 2 个属性分支 = 每帧至少 16 次全场景遍历；场景里每多一个物体，每个 Find 都更慢。")
    r.p("更糟的是 PlayerController.Update() 每帧遍历全部手牌并给每张牌 GetComponent<Toggle>() 十几次，"
        "CardUIDisPlay 每个实例在 Start 里 Find 两次，SetGrid 每帧写一次 layoutGroup.spacing。"
        "这几处叠加起来，在 20 张手牌时每帧会产生 200 次以上的组件查找与数十次 UI 重建。")
    r.p("建议（按性价比排序）：")
    r.bullet("把槽位 Transform 在 Awake 里缓存成字段，用 [SerializeField] 直接拖引用，彻底不 Find。")
    r.bullet("GetThisEquipGo 从 Update 里移出去，改成「装备变化时调用」，或直接读缓存 Transform 的 childCount。")
    r.bullet("手牌的可点性刷新从 Update 移到状态变化的瞬间（chuPaiState 的 setter / 事件）。")
    r.bullet("若确实需要运行时查找，用 FindFirstObjectByType<T>()（2022.2+）并只在初始化时查一次。")

    r.h3("P1-② 在 Update 里轮询 UI 状态，而不是订阅事件")
    r.p("典型三处：CardButton.Update 里补 toggle.group；ChouEnemyCardButton.Update 里读 toggle.isOn；"
        "PlayerController.Update 里刷新按钮可用性。前两处尤其危险——ChouEnemyCardButton 一旦读到 isOn 为 true，"
        "就会 Destroy(gameObject)，而 Destroy 是延迟到帧末执行的，所以当帧 Update 还会再跑一次副作用，"
        "第二次 GetGo() 已经返回 null，直接 NullReferenceException。")
    r.p("建议：Toggle 用 onValueChanged.AddListener；处理完立刻 SetIsOnWithoutNotify(false) 复位，"
        "避免「一次点击触发两次」这种典型现象。group / graphic 这类一次性初始化放 Awake 或 OnEnable。")

    r.h3("P1-③ yield return 0 与「靠帧序对齐」的协程")
    r.p("GeneralThiaData.cs:324 是 `yield return 0;`。它等价于 yield return null（等一帧），"
        "但 0 会被装箱成 object，语义也不表达意图。更严重的是 OutCrad 里同一帧 "
        "StartCoroutine 了两次 FunctionCard（无懈可击 + 原牌），两个协程都在下一帧恢复，"
        "执行顺序取决于注册顺序——这不是可以依赖的东西。")
    r.p("建议：改成 yield return null 并写明注释；需要顺序执行时用一个协程顺序 await，"
        "而不是开两个协程赌调度顺序；需要等动画结束时用回调或 WaitForSeconds，不要用「等一帧」。")

    r.h3("P1-④ 用字符串当卡牌 ID")
    r.p("全工程的卡牌身份是 GameObject.name（\"Sha\"、\"Shan\"、\"GuoHeChaiQiao\"……），"
        "靠 string == 比较、switch 分支和 GameObject.Find 名字查找串联。EnumType.cs 里已经定义好了 "
        "enum Card 和 enum Equip，但实测零引用——一套现成的类型安全 ID 体系被闲置，"
        "代码却在使用三套拼写不完全一致的字符串（见 2.2）。")
    r.p("建议：把 GameObject.name 与 enum 对齐（工程里两者拼写恰好一致，可以直接 Enum.TryParse），"
        "分发表用 Dictionary<CardId, Action> 或 switch 表达式。收益不只是可读性——"
        "改一个拼写错误时，编译器会帮你找出所有引用点，而不是靠运行时的静音失败。")

    r.h3("P1-⑤ 状态全部写成 public 字段")
    r.p("12 个文件里几乎所有状态都是 public 字段：GeneralThiaData 有 30+ 个，PlayerController 有 8 个 "
        "isEnemyOutXxx，GameController 有 10 个。任何脚本都能在任意时刻改任意状态，"
        "这也是前面「60 余处跨对象字段写入」的来源。")
    r.p("建议：[SerializeField] private + 只读属性暴露读；写操作收敛成方法（TrySetState / TakeDamage）。"
        "这不是为了「面向对象纯洁」，而是为了让「谁改了 chuPaiState」这个问题有唯一答案。")

    r.h3("P1-⑥ new Color(255, 255, 255, 255) 这类写法")
    r.p("CardUIDisPlay.cs:15/16/26/27 用了 new Color(255,255,255,255)、new Color(0,0,0,255)、new Color(0,0,0,0)。"
        "Color 的构造函数参数是 0–1 的浮点，传 255 得到的是 255.0 而不是 255/255。"
        "之所以「看起来正常」，是因为 UI 默认 shader 与 LDR 帧缓冲会把超过 1 的分量钳制掉。"
        "但本工程是 Linear 色彩空间（m_ActiveColorSpace: 1），一旦将来接了 HDR / Bloom / 后处理，"
        "这些值就会变成过曝的白色。")
    r.p("建议：白色用 Color.white，透明用 Color.clear，黑色用 Color.black；确实要给 0–255 值时用 Color32。")

    r.h3("P1-⑦ Input.mousePosition 直接当 UI 坐标用")
    r.p("CardUIDisPlay.cs:17 把 Input.mousePosition 赋给 CardTextBG.transform.position。"
        "这只在 Canvas 为 Screen Space-Overlay 且 scaleFactor 为 1 时成立；换成 Screen Space-Camera "
        "或改了 Canvas Scaler 就会飞出去。同时它忽略了 eventData 里已经给出的精确坐标。")
    r.p("建议：用 eventData.position + RectTransformUtility.ScreenPointToLocalPointInRectangle 换算，"
        "这对三种 Canvas 渲染模式都成立。")

    r.h3("P1-⑧ Instantiate / Destroy 的滥用与旧预制体格式")
    r.p("每次出牌都 Instantiate 一张牌预制体、Destroy 掉三个组件来「变成背面」、"
        "ChouEnemyCard 每次刷新都批量 Destroy 子物体再 Instantiate。这套做法在 2017 年就很常见，"
        "但在 2022 年有更好的替代：预制体变体、对象池、SetActive 切换正反面层。")
    r.p("另外，22 个预制体仍是旧序列化格式（serializedVersion: 5、m_PrefabParentObject），"
        "2022 导入时会自动升级为嵌套预制体。升级后请重点回归：Image 的 sprite 引用、"
        "UnityEvent（m_TypeName 里写死的 UnityEngine.UI 程序集名）是否还能正确绑定。"
        "升级本身不可逆，建议先复制一份工程再打开。")

    # ---- 4.3 ----
    r.h2("4.3 P2 C# 语法与工程规范现代化对照表")

    r.p("2022.3 使用 C# 9（.NET Standard 2.1）。下表左边是本工程现有的写法，右边是同一语义的现代写法，"
        "并注明出现位置。这些改动不涉及逻辑，风险低，适合作为「热身批次」。")

    r.table(
        ["#", "现有写法（本工程）", "建议写法", "位置示例"],
        [
            ["1", "GameController.Instance 手写单例，只在 null 时赋值",
             "双检 + 重复实例销毁 + OnDestroy 置空（见附录 A.1）", "GameController.cs:20-35"],
            ["2", "switch (name) 里 24 个 case 绝大多数是 return true",
             "switch 表达式 / 只列例外项，default 给 true", "EnemyAI.cs:81-176"],
            ["3", "if (a == X) { … } if (a == Y) { … } 连续判断",
             "if / else if，或用 switch 表达式返回值", "ChouEnemyCardButton.cs:31-62"],
            ["4", "私有字段 + 手写只读属性（每个类 10 行样板）",
             "public sealed class X { public string Name { get; } public X(...) { … } }",
             "CardController.cs:128-147、CardUIDisPlay.cs:123-142"],
            ["5", "for (int i = 0; i < list.Count; i++) 仅用于遍历",
             "foreach（或按需 for，不改）", "AudioController.cs:23/39、CardUIDisPlay.cs:96"],
            ["6", "线性扫描 List 找名字，每次 O(n)",
             "Dictionary<string, T>（构建一次，O(1) 查询）",
             "GeneralThiaData.cs:649-691、CardUIDisPlay.cs:94-120"],
            ["7", "transform.parent.gameObject.GetComponent<T>() 只查一层",
             "GetComponentInParent<T>()", "CardButton.cs:21"],
            ["8", "if (x == null) x = …; 判断后赋值",
             "?? 与 ??= 合并空值判断", "CardButton.cs:19-22、AudioController.cs:14"],
            ["9", "先赋 chuPaiState 再判断它（恒为 false）",
             "先判断后赋值（这不是风格问题，是 Bug，见 5.9-9）", "GameController.cs:289-291"],
            ["10", "public bool gender; // True 等于男",
             "enum Gender { Male, Female }（自解释，防止误传）", "AudioController.cs:6"],
            ["11", "enum PlayerAndEnemy { Null, Player, Enemy }",
             "成员名改 None（Null 与 null 字面量混淆）", "EnumType.cs:11"],
            ["12", "5 个 enum 集中在 EnumType.cs，无命名空间",
             "拆分为同名单文件，或统一 GameEnums.cs；并加 namespace", "EnumType.cs:1-54"],
            ["13", "无 asmdef，全部编译进 Assembly-CSharp",
             "按层拆 2–3 个 asmdef（Core / View / AI），缩短增量编译",
             "Assets/Scripts 根目录"],
            ["14", "类名/方法名拼写错误：CaedList、GeneralThiaData、"
                   "InitPlayeAndEnemy、currrentClickCardGo、audioLiatMan、DisTarGoChild",
             "CardEntry、GeneralState、InitPlayerAndEnemy、currentClickCard、"
             "audioListMale、ClearChildren", "多处，见第五章"],
            ["15", "魔数：1600（面板移出屏幕）、-80（间距）、"
                   "20/10（回合与响应计时）、4/2（起手与摸牌）",
             "private const 或 [SerializeField] 配置字段", "ChouEnemyCardButton.cs:37、"
             "SetGrid.cs:27、GameController.cs:46"],
        ],
        [0.8, 5.6, 6.4, 4.2],
        font_size=8.2,
    )
    r.caption("表 4-2　C# / 工程规范现代化对照（P2）")

    r.p("两点补充说明：")
    r.bullet("关于 record 与 init：语法上属于 C# 9，但需要 System.Runtime.CompilerServices.IsExternalInit "
             "这个类型，.NET Standard 2.1 里没有，Unity 也不提供。要用的话得自己补 10 行垫片。"
             "在只读数据类（CardEntry、CardXinXi）上，用「get-only 自动属性 + 构造函数」已经能达到同样效果，"
             "建议先用这个。")
    r.bullet("关于命名：拼音命名本身不是问题（这是卡牌规则的中文领域词），问题是不统一和拼错。"
             "建议保留拼音作为「卡牌 ID」，但把类型名、方法名统一为英文（CardId、PlayerState、TakeDamage），"
             "让 IDE 的自动补全更有用。")

    # ---- 4.4 ----
    r.h2("4.4 P3 结构层面的准备建议（本轮不落地）")

    r.p("以下四条都不是「语法问题」，但它们决定了这个项目能不能从「1v1 单机原型」长成「完整三国杀」。"
        "本报告不建议在本轮改动，只作为下一阶段的设计输入。")

    r.h3("① 用数据表替代硬编码牌堆")
    r.p("CardController.CreateCardGoList() 用 24 行 AddCardList(数量, cardGo[索引]) 硬编码了整套牌堆，"
        "而且靠 cardGo 的数组下标（0–23）对应牌种。加一张【闪电】或改一张牌的数量都要改代码。"
        "建议改为 ScriptableObject 资产（CardDatabase）或 [Serializable] 的条目列表："
        "每张牌一条记录（ID、名称、花色点数、美术、音频、效果类型），牌堆数量也在数据里。"
        "这样「标准包/军争包」这种扩展就变成了换一个资产。")

    r.h3("② 用效果分发替代 250 行 switch")
    r.p("GeneralThiaData.FunctionCard 是一个 250 行的 switch，且玩家分支与敌人分支的 12 个装备 case "
        "逐字相同。建议：把「结算」抽象成 ICardEffect（或 Dictionary<CardId, Action<CardContext>>），"
        "装备类效果只写一份，玩家/敌人通过上下文参数区分。这是让 12 个武将技能能加进来的前提。")

    r.h3("③ 用事件替代 8 个 isEnemyOutXxx 布尔")
    r.p("PlayerController 用 8 个 bool 记录「敌人刚出了什么牌」，EnemyAI 每帧轮询这些 bool 再结算。"
        "这是典型的「用标志位模拟消息」。改成一个队列（敌人出牌时 Enqueue，结算时 Dequeue）"
        "或者 C# event，就能消掉 Update 里那 215 行轮询代码，也顺手解决「同一事件被处理两次」的 Bug。")

    r.h3("④ 用对象池替代 Instantiate/Destroy")
    r.p("手牌在出牌、弃牌、被抽走时反复创建销毁。三国杀单局牌数在上百张量级，"
        "每次 Instantiate 都要走一次资源实例化（预制体 + Image + Toggle + 两个脚本）。"
        "用 UnityEngine.Pool.ObjectPool（2021+ 内置）或简单的 List 池，能显著减少 GC 与 Instantiate 尖峰。")

    # ======================= 五 =======================
    r.h1("五、逐文件问题清单（125 条）")
    r.p("本章按文件组织，每条给出「行号 / 问题 / 建议 / 级别」。级别定义：P0 阻断、P1 高、P2 中、P3 低。"
        "行号以当前代码为准；同一段代码的多个问题拆开列，便于逐条勾销。")

    files = []

    files.append(dict(
        name="5.1　AudioController.cs（64 行）",
        overview="职责单一，是 12 个文件里质量最好的一个。主要问题是拼音拼写、每次播放都线性扫描、"
                 "以及用 Play() 而不是 PlayOneShot 会打断正在播的语音。共 8 条。",
        rows=[
            ["1", "6", "public bool gender，靠注释说明 true 是男", "改 enum Gender { Male, Female }", "P2"],
            ["2", "7–8", "audioLiatMan / audioLiatGirl 拼写错误（Liat→List），且 List 直接 public",
             "重命名 audioListMale / audioListFemale；改 [SerializeField] private", "P2"],
            ["3", "14", "audioSource = GetComponent<AudioSource>() 覆盖 Inspector 引用；"
                         "若 AudioSource 在子物体上会拿到 null",
             "加 [RequireComponent(typeof(AudioSource))]；仅当为 null 时才 GetComponent", "P1"],
            ["4", "25 / 41", "audioList[i].name 未判空，列表含空元素即 NRE；用 == 比较名字",
             "构建 Dictionary<string, AudioClip>，用 TryGetValue", "P1"],
            ["5", "23–30 / 39–46", "每次播发音效都线性扫描整个列表（数十次字符串比较）",
             "Awake 时建字典，查询降为 O(1)", "P1"],
            ["6", "52–63", "audioSource.clip = …; Play() 会打断当前语音；查找失败返回 null 时静音且无提示",
             "改 PlayOneShot(clip)；null 时 Debug.LogWarning", "P1"],
            ["7", "52", "方法名 PlayAudio 与类名重复语义；拼音/英文命名混用",
             "统一命名（如 PlaySfx）", "P3"],
            ["8", "—", "无停止播放、无音量控制、无 OnDisable 处理", "视需要补 OnDisable 停止与音量字段", "P3"],
        ],
        total="P1 × 4　P2 × 2　P3 × 2　合计 8 条",
    ))

    files.append(dict(
        name="5.2　SetGrid.cs（34 行）",
        overview="文件很小，但有一个典型的「Update 里做一次性设置」的性能陷阱：每帧写 "
                 "layoutGroup.spacing 会让 Canvas 每帧安排一次布局重建。共 4 条。",
        rows=[
            ["1", "18–21", "Update 每帧调 SetGridSpacing()，每帧写 layoutGroup.spacing，"
                           "即使值没变也会把布局标脏，触发 Canvas 重建与合批失效",
             "比较缓存值再赋值；或只在子物体增删时调用（卡牌增删处 / "
             "OnRectTransformChildrenChanged）", "P1"],
            ["2", "25–27", "只有 childCount >= 6 一个阈值，魔数 -80",
             "阈值与间距提为 [SerializeField] 或 const", "P3"],
            ["3", "8–9 / 13–14", "用 GetComponent 缓存但不加 [RequireComponent]，字段未序列化",
             "加 [RequireComponent(typeof(GridLayoutGroup))]", "P2"],
            ["4", "24", "字段名 m_parent 不符合 Unity 习惯（m_ 前缀是内部字段约定），且与 transform 重复",
             "直接用 transform.childCount，删除冗余字段", "P3"],
        ],
        total="P1 × 1　P2 × 1　P3 × 2　合计 4 条",
    ))

    files.append(dict(
        name="5.3　EnumType.cs（54 行）",
        overview="这个文件最有意思：它定义了一套完整的类型安全 ID 体系，但全工程零引用。"
                 "代码宁愿用字符串。共 7 条。",
        rows=[
            ["1", "1–54", "5 个 enum 放在名为 EnumType.cs 的文件里，C# 约定一个文件一个公开类型",
             "拆为同名单文件；或统一 GameEnums.cs 并加注释说明为何集中", "P3"],
            ["2", "16–30", "enum Card 全项目零引用（实测），与字符串体系形成双份真相",
             "要么启用为唯一 ID（推荐），要么删除", "P1"],
            ["3", "32–46", "enum Equip 同样零引用", "同上", "P1"],
            ["4", "11", "PlayerAndEnemy.Null 用 Null 作成员名，与 null 字面量语义混淆，且零引用",
             "改 None", "P2"],
            ["5", "26", "ShunShouQianYan 缺 g，而代码/音频全用 ShunShouQianYang",
             "统一为 ShunShouQianYang（改枚举）", "P1"],
            ["6", "—", "无 [Flags]、无显式基类型；Card / Equip 名字过于泛化，"
                       "且不在命名空间内，易与未来类型冲突",
             "public enum CardId : byte，并加 namespace Game.Cards", "P2"],
            ["7", "—", "无文件头注释说明「拼音 ID 与美术资源名一一对应」这一隐含约定",
             "补注释或由数据表取代", "P3"],
        ],
        total="P1 × 3　P2 × 2　P3 × 2　合计 7 条",
    ))

    files.append(dict(
        name="5.4　CardButton.cs（38 行）",
        overview="38 行里有 2 个 P0。除了依赖缺口，它的 DOTween 用法（每次选中新建 tween、"
                 "永不回收）是典型的「能用但漏」写法。共 9 条。",
        rows=[
            ["1", "5", "using DG.Tweening; 但工程未导入 DOTween → CS0246", "导入 DOTween 或改协程", "P0"],
            ["2", "13", "FindGameObjectWithTag(\"Player\") 而 Tag 未定义 → UnityException",
             "添加 Tag，或改为序列化引用", "P0"],
            ["3", "17–23", "每帧检查 toggle.group == null 并赋值；初始化逻辑写在 Update 里",
             "移到 Awake / OnEnable：toggle.group ??= GetComponentInParent<ToggleGroup>()", "P1"],
            ["4", "21", "transform.parent.gameObject.GetComponent<ToggleGroup>() 只查一层父级；"
                        "卡牌若挂在更深层级会拿不到 group",
             "GetComponentInParent<ToggleGroup>()", "P1"],
            ["5", "29", "UI 用 DOMove（世界坐标/Transform.position）而非 DOAnchorPos；"
                        "Canvas 非 Overlay 或父级有缩放时会错位",
             "(RectTransform)transform 上做 DOAnchorPos", "P1"],
            ["6", "29–30", "每次选中都 new 一个 tween 并 SetAutoKill(false) → tween 永不回收，"
                           "反复选同一张牌会叠加多条 tween 竞争同一属性",
             "缓存 _tween：首次创建，之后 DORestart()", "P1"],
            ["7", "35", "DOPlayBackwards() 作用于该 target 上「当前」tween；若被 Kill 过会静默失败，"
                        "卡牌停在抬起位置",
             "显式缓存 tween 并 PlayBackwards；加兜底 SetPosition", "P1"],
            ["8", "8–9", "toggle / generalThiaData 两个 public 引用，由代码赋值",
             "[SerializeField] private，Inspector 拖拽", "P2"],
            ["9", "31", "直接写别的模块的状态 generalThiaData.currrentClickCardGo = gameObject",
             "通过事件/回调通知选中", "P3"],
        ],
        total="P0 × 2　P1 × 5　P2 × 1　P3 × 1　合计 9 条",
    ))

    files.append(dict(
        name="5.5　CardController.cs（147 行）",
        overview="牌堆管理 + 发牌动画。硬编码 24 种牌的索引、运行时 Destroy 组件、"
                 "DOMove 后 SetParent 导致跳位，是三处最需要动的。共 14 条。",
        rows=[
            ["1", "5", "using DG.Tweening; 但工程未导入 DOTween → CS0246", "导入 DOTween", "P0"],
            ["2", "76–101", "CreateCardGoList 用 24 行 AddCardList(数量, cardGo[下标]) 硬编码牌堆；"
                            "靠数组下标对应牌种，增删牌必须改代码，越界即崩",
             "改为数据表（ScriptableObject 或 [Serializable] 条目列表）+ 循环", "P1"],
            ["3", "21–26", "Update 每帧判断 cardLists.Count == 0 就重建牌堆，"
                           "资源重建放在 Update 里让时序不可预测",
             "移到 SendCard / TryDraw 的入口判断", "P1"],
            ["4", "39–42", "运行时 Destroy 掉 CardUIDisPlay / CardButton / Toggle 三个组件来「变成背面牌」",
             "用正面/背面两个预制体，或两个子层 SetActive 切换", "P1"],
            ["5", "54–61", "DOMove(tarGetPos.position) 移动 UI 后 SetParent(tarGetPos)（默认 "
                           "worldPositionStays = true）→ 父级缩放/锚点不同时牌会跳位",
             "DOAnchorPos + SetParent(p, false) + 复位 anchoredPosition / localScale", "P1"],
            ["6", "67–74", "Instantiate(cardLists[n-1].CardGo) 依赖「最后一个元素」，"
                           "与 46 行的 RemoveAt 强耦合，两次调用之间出错即取错牌",
             "抽成 TryDraw(out GameObject prefab) 原子操作", "P1"],
            ["7", "12", "List<CaedList> 类型名拼写错误（Caed→Card）", "重命名 CardEntry", "P2"],
            ["8", "59", "回调里写 GameController.Instance.isGetCard = true，表现层直接改流程层标志位；"
                        "Instance 可能为 null",
             "改为事件 OnCardArrived", "P2"],
            ["9", "46 / 69", "抽牌与移出牌堆分散在两个方法里", "合并为 TryDraw", "P2"],
            ["10", "128–147", "CaedList 用私有字段 + 手写只读属性，20 行样板",
             "public sealed class CardEntry { public string Name { get; } … }", "P2"],
            ["11", "56", "lambda 参数名 gameObject 与类型名同名，可读性差", "重命名为 card", "P3"],
            ["12", "67", "Instantiate(cardLists[…].CardGo) 返回 GameObject，可用泛型重载",
             "改用 Instantiate<T> 或明确类型", "P3"],
            ["13", "103–109", "洗牌算法本身正确，但无独立方法、无法复现（未固定随机种子）",
             "抽 Shuffle()，必要时暴露 seed 便于复现 Bug", "P3"],
            ["14", "119", "new CaedList(CardGo.ToString(), CardGo)——GameObject.ToString() 返回 name，"
                          "语义上是巧合",
             "改为 CardGo.name", "P3"],
        ],
        total="P0 × 1　P1 × 5　P2 × 4　P3 × 4　合计 14 条",
    ))

    files.append(dict(
        name="5.6　CardUIDisPlay.cs（142 行）",
        overview="悬停说明气泡。问题集中在三处：Color 的 0–255 误用、"
                 "每个实例都重建 24 条文案、以及把 Input.mousePosition 当 UI 坐标。共 10 条。",
        rows=[
            ["1", "15–16 / 26–27", "new Color(255,255,255,255) / new Color(0,0,0,255) / new Color(0,0,0,0)："
                                   "Color 构造参数是 0–1 浮点，255 会被当作 255.0；当前靠 LDR 钳制「看起来正常」，"
                                   "开 HDR/Bloom 后过曝",
             "Color.white / Color.black / Color.clear，或 Color32", "P1"],
            ["2", "17", "CardTextBG.transform.position = Input.mousePosition：屏幕坐标直接当世界/本地坐标，"
                        "仅在 Overlay + scale=1 时成立",
             "eventData.position + RectTransformUtility.ScreenPointToLocalPointInRectangle", "P1"],
            ["3", "32–33", "每个卡牌实例 Start 都 GameObject.Find(\"CardTextBG\") 两次（每次 O(场景物体数)）",
             "序列化引用，或由 Cardlist 统一注入", "P1"],
            ["4", "37–87", "每张牌实例都在 Start 里 new 24 个 CardXinXi 并 Add 24 次；"
                           "20 张手牌 = 480 次分配 + 24×20 条重复文案",
             "提为 static readonly 字典或 ScriptableObject 文案表", "P1"],
            ["5", "18", "GetCardName(name) == name 用「找不到返回 null」当存在性判断", "Dictionary.TryGetValue", "P2"],
            ["6", "94–120", "GetCardName / GetCardIntroduce 各线性扫描 24 条，逻辑相同只差返回字段",
             "一次 TryGetValue 同时取两项", "P2"],
            ["7", "7", "IPointerEnterHandler / ExitHandler 依赖 Graphic 的 Raycast Target，"
                       "卡背牌复用同一预制体时若关掉射线会失效",
             "在预制体上确认 Raycast Target，并在文档中注明", "P2"],
            ["8", "123–142", "CardXinXi 同样是私有字段 + 手写属性；文案里 ShunShouQianYang "
                             "与枚举 ShunShouQianYan 拼写不一致",
             "自动属性 + 统一 ID", "P2"],
            ["9", "13–22", "CardTextBG / IntroduceText 为空时无判空，直接解引用",
             "加 if (CardTextBG == null) return;", "P2"],
            ["10", "8", "cardXinXis 无访问修饰符（默认 private），风格不统一", "private readonly", "P3"],
        ],
        total="P1 × 4　P2 × 5　P3 × 1　合计 10 条",
    ))

    files.append(dict(
        name="5.7　ChouEnemyCard.cs（119 行）",
        overview="「抽敌人牌」面板。四个装备槽的刷新代码逐字重复 4 遍，"
                 "并且在运行时 AddComponent 两次，是最典型的复制粘贴型技术债。共 10 条。",
        rows=[
            ["1", "19", "FindGameObjectWithTag(\"Enemy\") 而 Tag 未定义 → UnityException", "添加 Tag 或改引用", "P0"],
            ["2", "24–32", "用 isUpDateList 布尔在 Update 里做「下次刷新」开关；调用方必须写两个字段"
                           "（isUpDateList = true; cardName = …）才能触发，存在读到半成品状态的风险",
             "改为 public void Show(string cardName) 内部一次赋值并刷新", "P1"],
            ["3", "34–88", "武器/防具/+1马/-1马 四个槽位的刷新代码逐字重复 4 遍，55 行",
             "抽 RefreshSlot(GameObject slot, GameObject equipped, bool isEquip)", "P1"],
            ["4", "44 / 57 / 70 / 83", "每次刷新都 AddComponent<Toggle>() + AddComponent<ChouEnemyCardButton>()；"
                                       "若预制体已自带这两个组件会重复添加，产生多份回调",
             "预制体预置组件，这里只 GetComponent", "P1"],
            ["5", "44", "运行时 AddComponent<Toggle>() 不设 group、不加 Graphic：没有 graphic 的 Toggle "
                        "点击不产生 isOn 变化；CardButton 至少在自己 Update 里补了 group，这里完全没有",
             "预制体自带 Toggle，或用 GetComponentInParent<ToggleGroup>() 统一设 group", "P1"],
            ["6", "39–43", "Instantiate(enemyData.weaponGo) 复制的其实是「场景里已存在的实例」而不是预制体，"
                           "会带上原实例的父级与组件状态",
             "区分数据（xxxPrefab）与实例（xxxInstance）两类字段并重命名", "P1"],
            ["7", "112–118", "DisTarGoChild 正向遍历 Destroy：当前因为 Destroy 延迟到帧末所以安全，"
                             "但一旦有人改成 DestroyImmediate 就会漏删/越界",
             "倒序遍历，或 DetachChildren 后统一销毁", "P1"],
            ["8", "92–109", "手牌刷新同样依赖克隆名；未处理 tarGo 为 null", "加判空", "P1"],
            ["9", "6", "类名 ChouEnemyCard（抽敌人牌的 UI）与 ChouEnemyCardButton 高度混淆",
             "改为 SpoilCardPanel / SpoilCardItem", "P3"],
            ["10", "36–87", "enemyData.weaponGo != null 与 isWeapon 两个真值来源同时存在，可能互相矛盾",
             "单一真值来源（以槽位 childCount 为准）", "P3"],
        ],
        total="P0 × 1　P1 × 7　P3 × 2　合计 10 条",
    ))

    files.append(dict(
        name="5.8　ChouEnemyCardButton.cs（110 行）",
        overview="全工程最危险的一个文件：副作用写在 Update 的轮询里，且 Destroy 自身后当帧仍会再进 Update，"
                 "第二次必然空引用。共 8 条。",
        rows=[
            ["1", "5", "using DG.Tweening; 但工程未导入 DOTween → CS0246", "导入 DOTween", "P0"],
            ["2", "25–64", "Update 每帧读 toggle.isOn，副作用（Destroy 自身、移动面板）写在轮询里："
                           "isOn 保持 true 会每帧重复执行；第二次 GetGo() 返回 null → NRE；"
                           "Destroy 延迟到帧末，当帧仍会再进一次 Update",
             "改 toggle.onValueChanged.AddListener；处理完 SetIsOnWithoutNotify(false)", "P1"],
            ["3", "19–21", "Start 里 3 次全局查找（Tag + 两个名字）；对象池复用时旧引用不更新",
             "序列化引用 / Awake + 注入", "P1"],
            ["4", "31 / 39 / 50 / 56", "卡牌 ID 用字符串字面量，且 ShunShouQianYang 与枚举 "
                                       "ShunShouQianYan 拼写不一致",
             "统一 enum / 常量", "P1"],
            ["5", "37 / 45 / 54 / 60", "chouEnemyCardGo.transform.DOLocalMove(new Vector3(1600,0,0), 0.3f) "
                                       "用魔数 1600 表示「移出屏幕」",
             "用面板 RectTransform 的收起锚点或 Screen.width 计算；抽 ClosePanel()", "P2"],
            ["6", "27–63", "4 组 if (cardName == \"…\") 平铺，isEquip 再分叉，4 条路径高度重复",
             "switch (cardName) + 提取 TakeFromHand / TakeEquip", "P2"],
            ["7", "66–76 / 78–109", "两处手写线性查找；GetEquip 四个 if 结构相同", "字典 / 数组遍历", "P2"],
            ["8", "33–34", "长链式调用跨行 .GetComponent<Image>().sprite，且未判 null",
             "抽 Sprite GetSprite(string id)", "P3"],
        ],
        total="P0 × 1　P1 × 3　P2 × 3　P3 × 1　合计 8 条",
    ))

    files.append(dict(
        name="5.9　GameController.cs（313 行）",
        overview="回合状态机。除了单例与每帧双 switch，最值得注意的是一条恒为 false 的判断"
                 "导致整段逻辑永远不执行（第 291 行）。共 11 条。",
        rows=[
            ["1", "20–35", "单例只在 instance == null 时赋值：重复实例不销毁、Instance 无空检查、"
                           "无 DontDestroyOnLoad、无 OnDestroy 置空；重载场景后 Instance 指向已销毁对象",
             "标准写法（见附录 A.1）", "P1"],
            ["2", "38–47", "Start 里 3 次 GameObject.Find*；并直接写 playerController.thisData.chuPaiState",
             "序列化注入 + 通过 PlayerController 的方法改状态", "P1"],
            ["3", "216–255", "PlayerOutCard 三个并列 if 处理三种状态，每个分支里又重复"
                             "「enemyTimer <= 0 ? … : …」8 行，至少 3 份拷贝",
             "抽 FinishNeedOutCard(bool isEnemyTurnOver)", "P1"],
            ["4", "286–312", "PlayerEndOutCard 先在第 289 行把 chuPaiState 赋为 QiPai，"
                             "第 291 行立刻判断它是否等于 NeedOutPai → 恒为 false，"
                             "整段 291–311 是死代码",
             "判断移到赋值之前，或删除该分支", "P1"],
            ["5", "50–180", "Update 里跑 120 行双 switch 状态机；一帧内改多个状态位，下一帧才生效，"
                            "状态迁移不可追踪",
             "抽 GameStateMachine.Tick(dt)，同一帧内驱动到稳定", "P2"],
            ["6", "124–127", "if (…) { } 空分支（死代码）", "删除或补注释说明有意为之", "P2"],
            ["7", "162–166", "敌人弃牌只处理「最后一张」，未循环到 Count <= HP（功能未完成）",
             "补循环；同一帧内可能只弃一张", "P2"],
            ["8", "10–14", "计时器字段是 public，被 PlayerController / EnemyAI 直接改写",
             "封装 SetTurnTimer() / SetResponseTimer()", "P2"],
            ["9", "66 / 75", "先给 slider.value 赋时间再减 deltaTime，显示慢一帧", "先减后赋", "P3"],
            ["10", "182", "方法名 InitPlayeAndEnemy 拼写错误（Player）", "改 InitPlayerAndEnemy", "P3"],
            ["11", "43–46", "魔数 4（起手牌）、20（回合计时）、2（摸牌）", "提为 const / 配置字段", "P3"],
        ],
        total="P1 × 4　P2 × 4　P3 × 3　合计 11 条",
    ))

    files.append(dict(
        name="5.10　PlayerController.cs（348 行）",
        overview="玩家侧交互。最突出的问题是 Update 里每帧遍历全部手牌 × 十余条规则设置 interactable，"
                 "以及四个几乎相同的「设置可点性」方法。共 10 条。",
        rows=[
            ["1", "20–29", "Awake 里 3 次查找；并直接写 thisData.playerAndEnemy / currentHP = maxHP，"
                           "而 maxHP 依赖 Inspector 先赋值，Awake 顺序不保证",
             "状态初始化交给 GeneralThiaData 自己负责", "P1"],
            ["2", "32–36", "Update 每帧调 NeedOutCardText()（每帧算文本、每帧 SetActive）+ "
                           "PlayerCardYesAndNoClick()（每帧遍历全部手牌 × 十余条规则设 interactable）；"
                           "20 张手牌时每帧 200+ 次 GetComponent<Toggle>()",
             "只在状态改变时刷新一次（chuPaiState 的 setter 或事件）", "P1"],
            ["3", "194–248", "CardNoClick / CardYesClick / DesCardNoClick / DesCardYesClick "
                             "四份几乎相同的循环",
             "合并为 SetCardsInteractable(Func<GameObject,bool> filter, bool value)", "P1"],
            ["4", "9 / 24–25", "qiPaiText / chuPaiText 用 GameObject.Find(\"QiPaiText\") 按名字取，改名即崩",
             "序列化引用", "P1"],
            ["5", "41–114", "12 个 case 中 8 个是同一句 if (isWuXie) text = \"请出无懈可击\"",
             "先算「是否需要无懈」再一次性赋值", "P2"],
            ["6", "46", "依赖 enemyAI.isNanMan 这种对方的内部语义来算文案",
             "由发送方给出「需要出什么牌 + 原因」", "P2"],
            ["7", "196 / 210 / 224 / 239", "每个方法都写 GameController.Instance.isGetCard = true，"
                                           "让 UI 刷新反过来触发数据重扫",
             "解耦为状态变化事件", "P2"],
            ["8", "253–325", "用 8 个 isEnemyOutXxx 布尔记录「敌人刚出了什么牌」，"
                             "由 EnemyAI 每帧轮询",
             "一次性的队列或事件（EnqueueCardPlayed）", "P2"],
            ["9", "331–347", "SetChuPaiZhuangTai 同时改自己、敌人、GameController 计时器（4 处）",
             "交由回合管理器统一改", "P2"],
            ["10", "11–18", "8 个 public bool 跨文件读写", "见 8，收敛为内部状态", "P2"],
        ],
        total="P1 × 4　P2 × 6　合计 10 条",
    ))

    files.append(dict(
        name="5.11　EnemyAI.cs（588 行）",
        overview="敌方 AI。两个确定性 Bug 最值得先修：ReceiveCardPlay 循环缺 break（同一张牌被重复打出）、"
                 "借刀杀人时 weaponGo 可能为 null。另外 215 行生效轮询几乎是 8 份相同模板。共 12 条。",
        rows=[
            ["1", "12–17", "Awake 里 FindGameObjectWithTag(\"Player\") 而 Tag 未定义；"
                           "currentHP = maxHP 同 5.10-1",
             "添加 Tag 或改序列化参考", "P0"],
            ["2", "20–24", "Update 每帧调两个大方法，其中 EnemyOutCardIsTaKeEffect 有 215 行、轮询 8 个 bool",
             "改事件驱动", "P1"],
            ["3", "81–176", "IsHaveMayOutCard 的 24 个 case 里 14 个直接 = true"
                            "（决斗/南蛮/万箭/无中及全部装备），96 行等价于 default: true",
             "反转默认值，只列出「不能出」的牌", "P1"],
            ["4", "181–396", "215 行，8 个 if (playerController.isEnemyOutXxx) 段落结构完全一致"
                             "（先判无懈 → 再结算），仅结算内容不同",
             "抽 TryConsumeWuXie() + ResolveXxx()，或表驱动", "P1"],
            ["5", "403–418", "ReceiveCardPlay 的 for 循环匹配到目标后没有 break，会继续遍历并对同一张牌"
                             "重复调用 OutCrad（同一张【杀】被结算两次）",
             "匹配后 return / break", "P1"],
            ["6", "478–479", "EnemyCardMovePlayerCard(thisData.weaponGo, …) 中 weaponGo 可能为 null"
                             "（借刀杀人触发时对方无武器）→ NRE",
             "判空 + 回退为随机弃一张手牌", "P1"],
            ["7", "424–574", "PlayerPlayCard 150 行 switch，8 个锦囊都是「先 ReceiveCardPlay(\"WuXieKeJi\") "
                             "再判 isOutWuXie」的相同样板",
             "与第 4 条合并抽取", "P1"],
            ["8", "28–58", "outCardTimer = 2 魔数计时，与 GameController 的 enemyTimer = 20 两套时间并行",
             "统一时间源（回合管理器）", "P2"],
            ["9", "231–232", "thisCard[Random.Range(0, Count)] 仅在外层判过 Count > 0；"
                             "中间若删过牌有越界风险",
             "局部变量保存长度并判空", "P2"],
            ["10", "583–587", "OutWuXieKeJi 直接改 playerController.thisData 的两个字段",
             "改为调用方法", "P2"],
            ["11", "64–74", "EnemyCard() 线性找第一张能出的牌，无难度/策略层次",
             "策略接口（后续扩展）", "P3"],
            ["12", "8", "outCardTimer 为 public，外部语义上依赖它",
             "[SerializeField] private", "P3"],
        ],
        total="P0 × 1　P1 × 6　P2 × 3　P3 × 2　合计 12 条",
    ))

    files.append(dict(
        name="5.12　GeneralThiaData.cs（727 行）",
        overview="全工程最大、风险最高的文件，也是唯一一个「缺 using 导致编译失败」的文件。"
                 "除了 P0，最紧急的是第 4 条：每帧 16 次 GameObject.Find。第 8 条与第 15 条是两个"
                 "「用 return/if 写错」的确定性 Bug。共 22 条。",
        rows=[
            ["1", "253 / 261 / 358 / 381", "调用 DOMove / DOLocalMove 扩展方法，但文件头没有 "
                                           "using DG.Tweening; → 即使导入 DOTween 仍 CS1061",
             "补 using DG.Tweening;", "P0"],
            ["2", "55–66", "Update 每帧调 GetThisEquipGo()，而它内部有 16 次 GameObject.Find"
                           "（4 槽 × 2 属性分支 × 2 角色）→ 每帧 16 次全场景遍历，"
                           "场景越大越慢，且每帧都跑",
             "槽位 Transform 在 Awake 缓存（序列化引用），"
             "GetThisEquipGo 只在装备变化时调用", "P1"],
            ["3", "8–42", "30+ 个 public 字段（血量、距离、12 个 bool、4 个 List、多个 GameObject），"
                          "任何脚本都能改任何状态",
             "[SerializeField] private + 只读属性 + 变更方法", "P1"],
            ["4", "46–52", "Start 里 4 次全局查找（TarGetPos / Enemy / Player / ChouEnemyCard）",
             "序列化引用 / 依赖注入", "P1"],
            ["5", "70–144", "GetThisEquipGo 里玩家与敌人两段完全对称的 8 个 if，每个槽位 2 次 Find",
             "表驱动：(slotName, isFlag, out go) 的循环", "P1"],
            ["6", "150–227", "OutCrad 150 行：外层 for + 玩家/敌人分支；玩家要求 Toggle.isOn，敌人不要求",
             "拆 PlayerOutCard / EnemyOutCard", "P1"],
            ["7", "156", "if (thisCard[i] == null) return; 用 return 而非 continue → "
                         "列表中间一个空引用就让后面的牌全部无法出",
             "改 continue", "P1"],
            ["8", "172 / 250", "用 toggle.graphic = null / Destroy(Toggle) 来「禁止点击」",
             "interactable = false，或 SetActive(false)", "P1"],
            ["9", "323–574", "FunctionCard 250 行 switch；其中玩家分支（399–456）与敌人分支（512–569）"
                             "的 12 个装备 case 逐字相同",
             "装备分支提前 return，共用一份", "P1"],
            ["10", "324", "yield return 0（装箱成 object）", "yield return null", "P1"],
            ["11", "469–476", "Sha 分支里两个 if 非互斥：决斗中先调 EnemyPlayCard(\"Sha\")，"
                              "若 chuPaiState 恰为 MayChuPai 又调一次 → 同一张杀结算两次",
             "改 if / else if", "P1"],
            ["12", "581–642", "Equip() 里按名字做 8 次 GameObject.Find 找装备槽",
             "缓存槽位表", "P1"],
            ["13", "649–691", "GetThisCardGo / GetThisEquipCardGo / GetCardGo 三个线性查找；"
                              "GetCardGo 在每次出牌与动画回调里都被调用",
             "建 Dictionary<string, GameObject>，随牌堆变更增量维护", "P1"],
            ["14", "716–726", "FindChild 递归时先递归子节点、后 Add 自己 → 列表顺序为后序"
                              "（叶子在前、父在后），并会把非卡牌的嵌套子物体也收进 thisCard",
             "明确只收集带 CardView 的叶子；或先 Add 再递归", "P1"],
            ["15", "697–709", "ThisCard 用 RemoveRange(0, Count) 清空后递归重建，每次都全量重建",
             "增量更新（增/删单张）", "P2"],
            ["16", "10–27", "12 个 bool 表达状态（isJiu / isNeedOutCard / isArmor / isWuXie / isOutWuXie / "
                            "isJueDou …），2^12 种组合里大部分非法",
             "状态机 + 计数器，或 [Flags] enum TurnFlags", "P2"],
            ["17", "58–65", "Input.GetKeyDown(KeyCode.S / D) 调试热键留在正式逻辑里",
             "#if UNITY_EDITOR 包裹或删除", "P2"],
            ["18", "170–171", "同一帧连开两个协程 FunctionCard（无懈 + 原牌），执行顺序依赖注册顺序",
             "用一个协程顺序 await", "P2"],
            ["19", "6", "类名 GeneralThiaData 拼写/语义不明（Thia？）；General 在 C# 里是敏感风格词",
             "改 GeneralState / HeroRuntime", "P2"],
            ["20", "8–9", "currentHP / maxHP 无范围约束：Hit 可减到负数，无死亡判定与事件",
             "加 IsDead 属性、Hit 内下限与 OnHpChanged 事件", "P2"],
            ["21", "34", "字段 tarGetPos 单数命名，由 Find 赋值", "targetPile，序列化", "P3"],
            ["22", "528", "（同上）拼音命名与英文命名混用：GetThisCardGo vs IsHaveMayOutCard",
             "统一英文方法名", "P3"],
        ],
        total="P0 × 1　P1 × 14　P2 × 6　P3 × 1　合计 22 条",
    ))

    for f in files:
        r.h2(f["name"])
        r.p(f["overview"])
        r.table(["#", "行号", "问题", "建议", "级别"], f["rows"],
                [0.9, 2.5, 7.0, 5.2, 1.4], font_size=8.0, level_col=4)
        r.caption("表 " + f["name"].split("　")[0].replace(".", "-") + "　" + f["total"])

    # ======================= 六 =======================
    r.h1("六、建议的改造顺序：四步渐进路线")

    r.p("125 条一次改完不现实，也不必要。建议按下面的顺序分四批，每批结束都能编译、能运行、能对比表现。"
        "核心原则：先让它跑起来，再让它跑得对，最后才是写得漂亮。")

    steps = [
        ("Step 0　备份与基线（0.5 天）",
         "把当前工程整体复制一份（含 Library 目录不要，只复制 Assets / ProjectSettings / Packages）。"
         "原因是 2022.3 一打开就会把 22 个旧格式预制体自动升级，而升级不可逆。"
         "然后在原始工程里把 SampleScene 按旧项目的层级重新搭好、挂上脚本、跑通「发牌 → 出牌 → 扣血」一条链路，"
         "录屏或截图作为「正确表现」的基线。没有基线，后面任何重构都无法判断是否改坏了。"),
        ("Step 1　解除阻断（0.5 天）",
         "只做三件事：(1) 导入 DOTween 并在 GeneralThiaData.cs 补 using DG.Tweening;；"
         "(2) 在 TagManager 里添加 Player / Enemy，给两个角色物体打标签（或改成序列化引用）；"
         "(3) 修掉第 291 行那条恒为 false 的判断，让结束出牌的逻辑真正生效。"
         "这一步结束的标志是：按 Play 能完整走完一个回合，控制台无红字。"),
        ("Step 2　机械替换（1–2 天）",
         "全是低风险、可逐文件 review 的改动：yield return 0 → null；"
         "new Color(255,255,255,255) → Color.white；transform.parent.gameObject.GetComponent<T>() → "
         "GetComponentInParent<T>()；for + Count → foreach；私有字段 + 手写属性 → 自动属性；"
         "拼写修正（CaedList、GeneralThiaData、InitPlayeAndEnemy…）；魔数提常量。"
         "这一步不碰逻辑，一次提交一个文件，方便回滚。"),
        ("Step 3　性能与 Bug（3–5 天）",
         "按收益排序：(1) 把 GeneralThiaData 每帧 16 次 GameObject.Find 干掉；"
         "(2) 把 SetGrid / PlayerController / ChouEnemyCardButton 里 Update 中的一次性逻辑移出去；"
         "(3) 修五个确定性 Bug（OutCrad 的 return→continue、ReceiveCardPlay 缺 break、"
         "FunctionCard 的 if 改 else if、PlayerEndOutCard 死代码、借刀杀人 weaponGo 判空）；"
         "(4) 手牌可点性改为状态变化时刷新一次。"
         "每一步之后用 Profiler 对比一次 GC Alloc 与帧时间，用数据说话。"),
        ("Step 4　结构（视项目规划，5 天以上）",
         "数据表化（CardDatabase ScriptableObject）、效果分发（ICardEffect / 字典）、"
         "事件化（替代 8 个 isEnemyOutXxx）、对象池、asdef 拆分、GeneralThiaData 拆分。"
         "这一批不再是「迁移」，而是「重写」——建议等单机 1v1 玩法稳定后再做，"
         "否则会把迁移风险和新功能风险叠在一起。"),
    ]
    for i, (title, body) in enumerate(steps):
        r.h3(title)
        r.p(body)

    r.p("关于提交粒度：建议 Step 1、Step 2 每完成一个文件就提交一次，提交信息写清「只改写法不改行为」。"
        "Step 3 每次只提交一个 Bug 或一个热点，并在提交信息里附上 Profiler 前后对比。"
        "这样万一哪次表现不对，能精确定位到是哪一类改动引入的。")

    # ======================= 七 =======================
    r.h1("七、附录 A　关键代码替换示例")
    r.p("以下片段都是「同一语义、不同写法」的对照，可直接对照修改；不涉及任何玩法改动。")

    r.h3("A.1　单例：GameController")
    r.p("现有问题：重复实例不销毁、Instance 无空检查、场景重载后指向已销毁对象。", size=8.5, color=GRAY)
    r.code("""
public sealed class GameController : MonoBehaviour
{
    public static GameController Instance { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);      // 重复实例直接销毁，避免两个回合机同时在跑
            return;
        }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;   // 场景重载后清空，防止「假 null」
    }
}
""")

    r.h3("A.2　槽位缓存：干掉每帧 16 次 GameObject.Find")
    r.p("对应 GeneralThiaData.cs:55–66 / 70–144。", size=8.5, color=GRAY)
    r.code("""
// 旧：每帧 16 次 Find，且逻辑重复 4 遍
void Update() { GetThisEquipGo(); }

// 新：槽位在编辑器里拖好，运行时零查找
[SerializeField] private RectTransform[] playerSlots; // 0 武器 1 防具 2 +1马 3 -1马
[SerializeField] private RectTransform[] enemySlots;

private Transform[] Slots => playerAndEnemy == PlayerAndEnemy.Player ? playerSlots : enemySlots;

public GameObject GetEquip(int slot)
{
    var t = Slots[slot];
    return t != null && t.childCount > 0 ? t.GetChild(0).gameObject : null;
}

// 装备/卸下时各调一次，而不是每帧
public void RefreshEquipFlags()
{
    isWeapon = GetEquip(0) != null;
    isArmor  = GetEquip(1) != null;
    isJiaMa  = GetEquip(2) != null;
    isJianMa = GetEquip(3) != null;
}
""")

    r.h3("A.3　字符串 ID → 枚举 + 字典")
    r.p("对应所有用 \"Sha\"、\"Shan\" 之类字面量的地方。工程里 GameObject.name 与 enum 成员拼写恰好一致，"
        "所以可以直接 Enum.TryParse。", size=8.5, color=GRAY)
    r.code("""
public enum CardId { Jiu, Sha, Shan, Tao, GuoHeChaiQiao, /* … */ WuZhongShengYou }

// 旧
switch (GO.name)
{
    case "GuoHeChaiQiao": enemyAI.PlayerPlayCard(name, 0); break;
    case "JueDou":        enemyAI.PlayerPlayCard(name, 1); break;
}

// 新（拼写错误在编译期就能发现；default 分支天然处理装备）
if (!Enum.TryParse<CardId>(GO.name, out var id)) return;

switch (id)
{
    case CardId.GuoHeChaiQiao: enemyAI.PlayerPlayCard(id, 0); break;
    case CardId.JueDou:        enemyAI.PlayerPlayCard(id, 1); break;
}
""")

    r.h3("A.4　Toggle：事件取代 Update 轮询")
    r.p("对应 ChouEnemyCardButton.cs:25–64，这是本工程最需要改的一处。", size=8.5, color=GRAY)
    r.code("""
private Toggle _toggle;
private bool _handled;          // 防止一次点击触发两遍

void Awake()
{
    _toggle = GetComponent<Toggle>();
    _toggle.onValueChanged.AddListener(OnToggleChanged);
}

void OnDestroy() => _toggle.onValueChanged.RemoveListener(OnToggleChanged);

void OnToggleChanged(bool isOn)
{
    if (!isOn || _handled) return;
    _handled = true;
    try
    {
        _owner.TakeCard(this);              // 只处理一次
        _toggle.SetIsOnWithoutNotify(false); // 立刻复位，避免「开了就一直是开」
    }
    finally
    {
        _handled = false;
    }
}
""")

    r.h3("A.5　协程：明确等待什么")
    r.p("对应 GeneralThiaData.cs:323–325 与 170–171。", size=8.5, color=GRAY)
    r.code("""
// 旧：等一帧，但写成 0；两个协程同帧启动，顺序靠调度器
IEnumerator FunctionCard(string name) { yield return 0; /* … */ }
StartCoroutine(FunctionCard(currentOutCardName));
StartCoroutine(FunctionCard(thisCard[i].name));

// 新：一个协程里按顺序做完，意图明确
IEnumerator ResolveBoth(string first, string second)
{
    yield return null;      // 等 UI 把牌飞出去，下一帧再结算（注释写清为什么等）
    Resolve(first);
    Resolve(second);
}
StartCoroutine(ResolveBoth(currentOutCardName, thisCard[i].name));
""")

    r.h3("A.6　UI 补间：缓存 Tween 并回收")
    r.p("对应 CardButton.cs:25–37。", size=8.5, color=GRAY)
    r.code("""
private RectTransform _rect;
private Vector2 _basePos;
private Tween _liftTween;

void Awake()
{
    _rect = (RectTransform)transform;
    _basePos = _rect.anchoredPosition;
    _liftTween = _rect.DOAnchorPos(_basePos + Vector2.up * 30f, 0.1f)
                      .SetAutoKill(false)
                      .SetEase(Ease.OutQuad)
                      .Pause();          // 先建好、不播
}

public void SetSelected(bool selected)
{
    if (selected) _liftTween.PlayForward();
    else          _liftTween.PlayBackwards();
}

void OnDisable()
{
    _liftTween.Rewind();             // 复位
    _rect.DOKill();                  // 防止对象池复用时残留动画
}
""")

    r.h3("A.7　颜色与鼠标坐标")
    r.p("对应 CardUIDisPlay.cs:13–28。", size=8.5, color=GRAY)
    r.code("""
// 旧
CardTextBG.GetComponent<Image>().color = new Color(255, 255, 255, 255);
IntroduceText.color = new Color(0, 0, 0, 255);
CardTextBG.transform.position = Input.mousePosition;

// 新
if (_bg == null) return;
_bg.color   = Color.white;
_text.color = Color.black;
RectTransformUtility.ScreenPointToLocalPointInRectangle(
    _bg.rectTransform, eventData.position, eventData.enterEventCamera, out var local);
_bg.rectTransform.localPosition = local;
""")

    r.h3("A.8　布局：只在真正变化时写入")
    r.p("对应 SetGrid.cs:18–33。", size=8.5, color=GRAY)
    r.code("""
private int _lastCount = -1;

void Update()
{
    int count = transform.childCount;
    if (count == _lastCount) return;   // 绝大多数帧在这里就返回
    _lastCount = count;
    _layout.spacing = count >= 6 ? new Vector2(-80f, 0f) : Vector2.zero;
}
""")

    # ======================= 八 =======================
    r.h1("八、附录 B　上线前自检清单")
    r.p("可作为 Step 1 / Step 2 的验收单，逐项打勾。")

    checks = [
        ("编译", "Project 能无 Error 编译（当前会因 DG.Tweening 报 CS0246 / CS1061）"),
        ("编译", "Build 无 Warning 中的 CS0618（Obsolete API）"),
        ("配置", "TagManager 里有 Player / Enemy，场景中两个角色已打标签"),
        ("配置", "SampleScene 里 12 个脚本都已挂载，引用字段无 None"),
        ("配置", "22 个预制体升级后逐个打开，Image sprite 与 Button 事件仍在"),
        ("运行", "能完整走完：起手发牌 4 张 → 出牌 → 敌方响应 → 弃牌 → 换回合"),
        ("运行", "【杀】【闪】【桃】【酒】【无懈可击】各触发一次，语音正确"),
        ("运行", "抽敌人牌面板（过河拆桥 / 顺手牵羊）能正常打开与关闭"),
        ("运行", "控制台在整个流程中无 Exception、无 NullReferenceException"),
        ("性能", "Profiler 中 GameController/GeneralThiaData 的 Update 耗时 < 0.1 ms"),
        ("性能", "Profiler 中每帧 GC Alloc 接近 0（当前每帧都有字符串与装箱分配）"),
        ("性能", "手牌 20 张时，Slider 拖动与点击无明显掉帧"),
        ("规范", "没有残留的 yield return 0 / GameObject.Find 在 Update 内"),
        ("规范", "没有 new Color(255, …) 形式的颜色"),
        ("规范", "没有 public 状态字段被跨类直接赋值（grep 一遍 chuPaiState = / currentHP =）"),
        ("规范", "卡牌 ID 全部走 enum 或常量，无裸字符串比较"),
        ("文档", "保留一份「原工程正确表现」的录屏，便于回归对比"),
    ]
    r.table(["类别", "检查项", "状态"],
            [[c, t, "□"] for c, t in checks],
            [1.8, 13.6, 1.6], font_size=8.6)

    r.p("")
    r.p("最后一句提醒：这批代码里最贵的不是那 125 条问题，而是「表现层与逻辑层完全混在一起」——"
        "卡牌动画、UI 可点性、回合状态、出牌结算全部写在同一个 Update 循环里。"
        "迁移到 2022 并不会自动解决这件事；但正因为要迁移，现在是顺手把它拆开的唯一好时机。"
        "如果本轮只做 Step 0–2，也请至少把 GeneralThiaData 的 Update 清空——"
        "它是一个每小时都在消耗性能、却对玩法没有任何贡献的循环。")

    move_captions_above_tables(doc)
    r.save(OUT_PATH)
    return OUT_PATH


def move_captions_above_tables(doc):
    """把「表 x-x」图注从表格下方移到表格上方（中文科技文献惯例），并保持与表同页。"""
    body = doc.element.body
    to_move = []
    for i, el in enumerate(body):
        if el.tag != qn("w:tbl"):
            continue
        for j in range(i + 1, min(i + 3, len(body))):
            nxt = body[j]
            if nxt.tag != qn("w:p"):
                continue
            text = "".join(n.text or "" for n in nxt.iter(qn("w:t")))
            if text.strip().startswith("表 "):
                to_move.append((el, nxt))
                break
            if text.strip():
                break
    for tbl, cap in to_move:
        body.remove(cap)
        tbl.addprevious(cap)
        pPr = cap.find(qn("w:pPr"))
        if pPr is not None and pPr.find(qn("w:keepNext")) is None:
            pPr.append(OxmlElement("w:keepNext"))


if __name__ == "__main__":
    os.makedirs(OUT_DIR, exist_ok=True)
    path = build()
    print("SAVED:", path)
    print("SIZE:", os.path.getsize(path))
