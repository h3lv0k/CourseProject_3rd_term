# -*- coding: utf-8 -*-
"""
Скрипт объединения разделов пояснительной записки (01_chapter1.md, 02_chapter2.md, 03_chapter3.md)
в единый документ Word (docs/report/Пояснительная_записка.docx) с оформлением по ГОСТ
и методическим рекомендациям Московского политехнического университета.
"""

from __future__ import annotations

import json
import re
import struct
import urllib.request
from pathlib import Path

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_ALIGN_VERTICAL
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement, parse_xml
from docx.oxml.ns import nsdecls, qn
from docx.shared import Cm, Mm, Pt, RGBColor


BASE_DIR = Path(__file__).resolve().parent
INPUT_FILES = [
    BASE_DIR / "01_chapter1.md",
    BASE_DIR / "02_chapter2.md",
    BASE_DIR / "03_chapter3.md",
]
OUTPUT_FILE = BASE_DIR / "Пояснительная_записка.docx"
TASK_OUTPUT_FILE = BASE_DIR / "Задание_на_КП.docx"
IMAGES_DIR = BASE_DIR / "images"
MAX_DIAGRAM_HEIGHT_MM = 175.0

STUDENT_FULL_NAME = "Пронякин Роман Вадимович"
STUDENT_SHORT_NAME = "Пронякин Р.В."
STUDENT_GROUP = "251-337"
PROFILE_NAME = "Программное обеспечение игровой компьютерной индустрии"
PROJECT_TOPIC = "Разработка веб-игры для управления дорожным движением"
DISCIPLINE_NAME = "Объектно-ориентированное программирование"

BODY_FONT = "Times New Roman"
CODE_FONT = "Consolas"
BLACK = RGBColor(0, 0, 0)
TEXT_WIDTH_MM = 170.0  # 210 мм - 30 мм (левое) - 10 мм (правое)


def set_run_font(run, font_name: str = BODY_FONT, size_pt: float = 14.0, bold: bool | None = None, italic: bool | None = None) -> None:
    """Настраивает шрифт и размер для run, включая XML-атрибуты rFonts для кириллицы."""
    run.font.name = font_name
    run.font.size = Pt(size_pt)
    run.font.color.rgb = BLACK
    if bold is not None:
        run.bold = bold
    if italic is not None:
        run.italic = italic

    rPr = run._r.get_or_add_rPr()
    rFonts = rPr.find(qn("w:rFonts"))
    if rFonts is None:
        rFonts = OxmlElement("w:rFonts")
        rPr.insert(0, rFonts)
    rFonts.set(qn("w:ascii"), font_name)
    rFonts.set(qn("w:hAnsi"), font_name)
    rFonts.set(qn("w:cs"), font_name)
    rFonts.set(qn("w:eastAsia"), font_name)


def configure_page_setup(section) -> None:
    """Устанавливает формат А4 и поля согласно методическим рекомендациям."""
    section.page_width = Mm(210)
    section.page_height = Mm(297)
    section.left_margin = Mm(30)
    section.right_margin = Mm(10)
    section.top_margin = Mm(20)
    section.bottom_margin = Mm(20)
    section.header_distance = Mm(10)
    section.footer_distance = Mm(10)


def configure_styles(doc: Document) -> None:
    """Настраивает базовые стили Normal, Heading 1, Heading 2 и Heading 3."""
    normal = doc.styles["Normal"]
    normal.font.name = BODY_FONT
    normal.font.size = Pt(14)
    normal.font.color.rgb = BLACK
    rPr = normal._element.get_or_add_rPr()
    rFonts = OxmlElement("w:rFonts")
    for attr in ("w:ascii", "w:hAnsi", "w:cs", "w:eastAsia"):
        rFonts.set(qn(attr), BODY_FONT)
    rPr.insert(0, rFonts)

    pf = normal.paragraph_format
    pf.line_spacing = 1.5
    pf.first_line_indent = Cm(1.25)
    pf.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
    pf.space_before = Pt(0)
    pf.space_after = Pt(0)

    heading_specs = {
        "Heading 1": {"size": 14, "before": 0, "after": 12, "page_break": True},
        "Heading 2": {"size": 14, "before": 12, "after": 6, "page_break": False},
        "Heading 3": {"size": 14, "before": 8, "after": 4, "page_break": False},
    }
    for style_name, spec in heading_specs.items():
        style = doc.styles[style_name]
        style.font.name = BODY_FONT
        style.font.size = Pt(spec["size"])
        style.font.bold = True
        style.font.color.rgb = BLACK
        h_rPr = style._element.get_or_add_rPr()
        h_rFonts = OxmlElement("w:rFonts")
        for attr in ("w:ascii", "w:hAnsi", "w:cs", "w:eastAsia"):
            h_rFonts.set(qn(attr), BODY_FONT)
        h_rPr.insert(0, h_rFonts)

        h_pf = style.paragraph_format
        h_pf.alignment = WD_ALIGN_PARAGRAPH.CENTER
        h_pf.first_line_indent = Cm(0)
        h_pf.line_spacing = 1.5
        h_pf.space_before = Pt(spec["before"])
        h_pf.space_after = Pt(spec["after"])
        h_pf.keep_with_next = True
        h_pf.page_break_before = spec["page_break"]


def enable_auto_update_fields(doc: Document) -> None:
    """Включает автоматическое обновление полей (номера страниц, оглавление) при открытии в Word."""
    settings = doc.settings.element
    if settings.find(qn("w:updateFields")) is None:
        update_fields = OxmlElement("w:updateFields")
        update_fields.set(qn("w:val"), "true")
        settings.append(update_fields)


def add_page_number_header(section) -> None:
    """Добавляет сквозную нумерацию страниц в правом верхнем углу колонтитула."""
    header = section.header
    header.is_linked_to_previous = False
    p = header.paragraphs[0]
    p.alignment = WD_ALIGN_PARAGRAPH.RIGHT
    p.paragraph_format.first_line_indent = Cm(0)
    p.paragraph_format.space_before = Pt(0)
    p.paragraph_format.space_after = Pt(0)
    p.paragraph_format.line_spacing = 1.0

    run_begin = p.add_run()
    set_run_font(run_begin, BODY_FONT, 12)
    fld_begin = OxmlElement("w:fldChar")
    fld_begin.set(qn("w:fldCharType"), "begin")
    run_begin._r.append(fld_begin)

    run_instr = p.add_run()
    set_run_font(run_instr, BODY_FONT, 12)
    instr = OxmlElement("w:instrText")
    instr.set(qn("xml:space"), "preserve")
    instr.text = " PAGE "
    run_instr._r.append(instr)

    run_sep = p.add_run()
    set_run_font(run_sep, BODY_FONT, 12)
    fld_sep = OxmlElement("w:fldChar")
    fld_sep.set(qn("w:fldCharType"), "separate")
    run_sep._r.append(fld_sep)

    run_val = p.add_run("3")
    set_run_font(run_val, BODY_FONT, 12)

    run_end = p.add_run()
    set_run_font(run_end, BODY_FONT, 12)
    fld_end = OxmlElement("w:fldChar")
    fld_end.set(qn("w:fldCharType"), "end")
    run_end._r.append(fld_end)


def add_simple_paragraph(
    doc: Document,
    text: str = "",
    *,
    align: WD_ALIGN_PARAGRAPH = WD_ALIGN_PARAGRAPH.LEFT,
    size: float = 14.0,
    bold: bool = False,
    italic: bool = False,
    line_spacing: float = 1.15,
    indent_cm: float = 0.0,
    space_before: float = 0.0,
    space_after: float = 0.0,
) -> None:
    """Добавляет параграф с точным форматированием для титульного листа и задания."""
    p = doc.add_paragraph()
    pf = p.paragraph_format
    pf.alignment = align
    pf.line_spacing = line_spacing
    pf.first_line_indent = Cm(indent_cm)
    pf.space_before = Pt(space_before)
    pf.space_after = Pt(space_after)
    if text:
        run = p.add_run(text)
        set_run_font(run, BODY_FONT, size, bold=bold, italic=italic)


def build_task_page(doc: Document) -> None:
    """Формирует лист задания на курсовой проект (Приложение 2)."""
    add_simple_paragraph(
        doc,
        "ФЕДЕРАЛЬНОЕ ГОСУДАРСТВЕННОЕ АВТОНОМНОЕ ОБРАЗОВАТЕЛЬНОЕ\n"
        "УЧРЕЖДЕНИЕ ВЫСШЕГО ОБРАЗОВАНИЯ\n"
        "«МОСКОВСКИЙ ПОЛИТЕХНИЧЕСКИЙ УНИВЕРСИТЕТ»",
        align=WD_ALIGN_PARAGRAPH.CENTER,
        size=12.0,
        bold=True,
        line_spacing=1.15,
        space_after=6,
    )
    add_simple_paragraph(
        doc,
        "Факультет Информационных технологий\n"
        "Кафедра Информатики и информационных технологий\n"
        "Направление подготовки 09.03.02 «Информационные системы и технологии»\n"
        f"Профиль «{PROFILE_NAME}»",
        align=WD_ALIGN_PARAGRAPH.CENTER,
        size=12.0,
        line_spacing=1.15,
        space_after=10,
    )
    add_simple_paragraph(
        doc,
        "УТВЕРЖДАЮ\n"
        "Зав. каф., к.т.н. Е.В. Булатников\n"
        "«___» _____________ 202_ г.",
        align=WD_ALIGN_PARAGRAPH.RIGHT,
        size=12.0,
        line_spacing=1.15,
        space_after=14,
    )
    add_simple_paragraph(
        doc,
        "ЗАДАНИЕ НА КУРСОВОЙ ПРОЕКТ",
        align=WD_ALIGN_PARAGRAPH.CENTER,
        size=14.0,
        bold=True,
        space_after=12,
    )
    add_simple_paragraph(
        doc,
        f"Студент: {STUDENT_FULL_NAME}, группа {STUDENT_GROUP}\n"
        f"Тема: «{PROJECT_TOPIC}»",
        align=WD_ALIGN_PARAGRAPH.LEFT,
        size=12.5,
        line_spacing=1.25,
        space_after=8,
    )
    task_items = [
        "1. Срок представления работы к защите: «___» _____________ 202_ г.",
        "2. Исходные данные для выполнения работы: методические рекомендации по написанию курсового проекта, требования по дисциплине «Объектно-ориентированное программирование» (направление «Геймдев»), технологический стек C# / .NET 9 / ASP.NET Core Blazor / System.Text.Json.",
        "3. Содержание курсового проекта: введение, аналитическая часть (анализ предметной области, обзор аналогов, обоснование стека и функциональных требований), практическая часть (проектирование ООП-архитектуры, реализация доменной модели, игрового движка, JSON-хранилища и веб-интерфейса, тестирование), заключение, список использованной литературы.",
        "4. Перечень графического материала: схема многослойной архитектуры (рисунок), диаграмма классов ООП и диаграмма последовательности тика симуляции (рисунки), скриншоты интерфейса приложения (рисунки), сравнительные и тестовые таблицы, листинги программного кода.",
        "5. Литература и прочие материалы, рекомендуемые студенту для изучения: приведены в списке использованной литературы пояснительной записки (11 источников).",
        "6. Дата выдачи задания: «___» _____________ 202_ г.",
        "7. Руководитель: _____________ / ________________________ /",
        f"8. Задание к исполнению принял: _____________ / {STUDENT_SHORT_NAME} /",
    ]
    for item in task_items:
        add_simple_paragraph(
            doc,
            item,
            align=WD_ALIGN_PARAGRAPH.LEFT,
            size=12.0,
            line_spacing=1.2,
            space_after=4,
        )


def build_title_and_task_pages(doc: Document) -> None:
    """Формирует титульный лист (Приложение 1) и лист задания (Приложение 2) без номеров страниц."""
    # Страница 1: Титульный лист
    add_simple_paragraph(
        doc,
        "ФЕДЕРАЛЬНОЕ ГОСУДАРСТВЕННОЕ АВТОНОМНОЕ ОБРАЗОВАТЕЛЬНОЕ\n"
        "УЧРЕЖДЕНИЕ ВЫСШЕГО ОБРАЗОВАНИЯ\n"
        "«МОСКОВСКИЙ ПОЛИТЕХНИЧЕСКИЙ УНИВЕРСИТЕТ»",
        align=WD_ALIGN_PARAGRAPH.CENTER,
        size=13,
        bold=True,
        line_spacing=1.15,
        space_after=12,
    )
    add_simple_paragraph(
        doc,
        "Факультет Информационных технологий\n"
        "Кафедра Информатики и информационных технологий\n"
        "Направление подготовки 09.03.02 «Информационные системы и технологии»\n"
        f"Профиль «{PROFILE_NAME}»",
        align=WD_ALIGN_PARAGRAPH.CENTER,
        size=13,
        line_spacing=1.25,
        space_after=44,
    )
    add_simple_paragraph(
        doc,
        "КУРСОВОЙ ПРОЕКТ",
        align=WD_ALIGN_PARAGRAPH.CENTER,
        size=18,
        bold=True,
        space_after=18,
    )
    add_simple_paragraph(
        doc,
        f"Тема: «{PROJECT_TOPIC}»",
        align=WD_ALIGN_PARAGRAPH.CENTER,
        size=14,
        bold=True,
        line_spacing=1.35,
        space_after=12,
    )
    add_simple_paragraph(
        doc,
        f"Дисциплина: «{DISCIPLINE_NAME}»",
        align=WD_ALIGN_PARAGRAPH.CENTER,
        size=14,
        space_after=52,
    )
    add_simple_paragraph(
        doc,
        f"Выполнил: студент группы {STUDENT_GROUP}   _____________ / {STUDENT_SHORT_NAME} /\n"
        "                                                                  (Подпись)     Дата: __.__.202_\n\n"
        "Проверил: руководитель КП                _____________ / ________________________ /\n"
        "                                                                  (Подпись)     Дата: __.__.202_",
        align=WD_ALIGN_PARAGRAPH.LEFT,
        size=12.5,
        line_spacing=1.25,
        space_after=68,
    )
    add_simple_paragraph(
        doc,
        "Москва\n2026",
        align=WD_ALIGN_PARAGRAPH.CENTER,
        size=14,
        line_spacing=1.2,
    )

    doc.add_page_break()

    # Страница 2: Задание на курсовой проект
    build_task_page(doc)


def build_toc_page(doc: Document, toc_entries: list[tuple[int, str]]) -> None:
    """Создаёт страницу «ОГЛАВЛЕНИЕ» с обновляемым полем Word TOC и резервным списком разделов."""
    add_simple_paragraph(
        doc,
        "ОГЛАВЛЕНИЕ",
        align=WD_ALIGN_PARAGRAPH.CENTER,
        size=14,
        bold=True,
        line_spacing=1.5,
        space_after=12,
    )

    p = doc.add_paragraph()
    p.paragraph_format.first_line_indent = Cm(0)
    p.paragraph_format.line_spacing = 1.5
    p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.LEFT

    r_begin = p.add_run()
    set_run_font(r_begin, BODY_FONT, 14)
    fld_begin = OxmlElement("w:fldChar")
    fld_begin.set(qn("w:fldCharType"), "begin")
    r_begin._r.append(fld_begin)

    r_instr = p.add_run()
    set_run_font(r_instr, BODY_FONT, 14)
    instr = OxmlElement("w:instrText")
    instr.set(qn("xml:space"), "preserve")
    instr.text = ' TOC \\o "1-2" \\h \\z \\u '
    r_instr._r.append(instr)

    r_sep = p.add_run()
    set_run_font(r_sep, BODY_FONT, 14)
    fld_sep = OxmlElement("w:fldChar")
    fld_sep.set(qn("w:fldCharType"), "separate")
    r_sep._r.append(fld_sep)

    for idx, (level, title) in enumerate(toc_entries):
        prefix = "" if level == 1 else "    "
        suffix = "\n" if idx < len(toc_entries) - 1 else ""
        r_entry = p.add_run(f"{prefix}{title}{suffix}")
        set_run_font(r_entry, BODY_FONT, 14, bold=(level == 1))

    r_end = p.add_run()
    set_run_font(r_end, BODY_FONT, 14)
    fld_end = OxmlElement("w:fldChar")
    fld_end.set(qn("w:fldCharType"), "end")
    r_end._r.append(fld_end)

    add_simple_paragraph(
        doc,
        "Примечание: для автоматического заполнения номеров страниц в Microsoft Word откройте контекстное меню оглавления и выберите «Обновить поле» (или нажмите Ctrl+A и F9).",
        align=WD_ALIGN_PARAGRAPH.LEFT,
        size=10.5,
        italic=True,
        line_spacing=1.15,
        space_before=12,
    )


def normalize_inline_math(text: str) -> str:
    """Преобразует простые LaTeX-выражения в читаемую типографику Unicode для Word."""
    replacements = {
        "$|X_1 - X_2| + |Y_1 - Y_2|$": "|X₁ − X₂| + |Y₁ − Y₂|",
    }
    for src, dst in replacements.items():
        text = text.replace(src, dst)
    return text


INLINE_TOKEN_RE = re.compile(r"(\*\*[^*]+\*\*|\*[^*]+\*|`[^`]+`)")


def add_formatted_runs(paragraph, text: str, size_pt: float = 14.0, base_bold: bool = False, base_italic: bool = False) -> None:
    """Разбирает встроенную разметку Markdown (**жирный**, *курсив*, `код`) и добавляет runs."""
    text = normalize_inline_math(text)
    pos = 0
    for match in INLINE_TOKEN_RE.finditer(text):
        if match.start() > pos:
            run = paragraph.add_run(text[pos:match.start()])
            set_run_font(run, BODY_FONT, size_pt, bold=base_bold, italic=base_italic)

        token = match.group(0)
        if token.startswith("**") and token.endswith("**"):
            inner = token[2:-2]
            add_formatted_runs(paragraph, inner, size_pt=size_pt, base_bold=True, base_italic=base_italic)
        elif token.startswith("*") and token.endswith("*"):
            inner = token[1:-1]
            add_formatted_runs(paragraph, inner, size_pt=size_pt, base_bold=base_bold, base_italic=True)
        elif token.startswith("`") and token.endswith("`"):
            inner = token[1:-1]
            run = paragraph.add_run(inner)
            set_run_font(run, BODY_FONT, size_pt, bold=base_bold, italic=base_italic)

        pos = match.end()

    if pos < len(text):
        run = paragraph.add_run(text[pos:])
        set_run_font(run, BODY_FONT, size_pt, bold=base_bold, italic=base_italic)


def get_png_size(png_path: Path) -> tuple[int, int]:
    """Считывает ширину и высоту PNG-изображения из заголовка IHDR."""
    data = png_path.read_bytes()
    return struct.unpack(">II", data[16:24])


def ensure_mermaid_png(mermaid_code: str, diagram_idx: int) -> Path | None:
    """Возвращает путь к PNG-изображению диаграммы Mermaid (при отсутствии рендерит через Kroki)."""
    IMAGES_DIR.mkdir(parents=True, exist_ok=True)
    png_path = IMAGES_DIR / f"diagram_{diagram_idx}.png"
    if png_path.exists() and png_path.stat().st_size > 0:
        return png_path

    try:
        body = json.dumps(
            {
                "diagram_source": mermaid_code.strip(),
                "diagram_type": "mermaid",
                "output_format": "png",
            }
        ).encode("utf-8")
        req = urllib.request.Request(
            "https://kroki.io/",
            data=body,
            headers={"Content-Type": "application/json", "User-Agent": "Mozilla/5.0"},
        )
        with urllib.request.urlopen(req, timeout=30) as resp:
            png_path.write_bytes(resp.read())
        return png_path
    except Exception:
        return None


def add_mermaid_diagram(doc: Document, lines: list[str], diagram_idx: int) -> None:
    """Вставляет отрендеренное PNG-изображение диаграммы Mermaid по центру с масштабированием под поля А4."""
    png_path = ensure_mermaid_png("\n".join(lines), diagram_idx)
    if png_path is None:
        add_code_block(doc, lines, "mermaid")
        return

    px_w, px_h = get_png_size(png_path)
    ratio = px_w / px_h if px_h else 1.0

    width_mm = TEXT_WIDTH_MM
    height_mm = width_mm / ratio
    if height_mm > MAX_DIAGRAM_HEIGHT_MM:
        height_mm = MAX_DIAGRAM_HEIGHT_MM
        width_mm = height_mm * ratio

    p = doc.add_paragraph()
    p.paragraph_format.first_line_indent = Cm(0)
    p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.line_spacing = 1.0
    p.paragraph_format.space_before = Pt(6)
    p.paragraph_format.space_after = Pt(4)
    p.paragraph_format.keep_with_next = True

    run = p.add_run()
    run.add_picture(str(png_path), width=Mm(width_mm), height=Mm(height_mm))


def add_code_block(doc: Document, lines: list[str], lang: str) -> None:
    """Оформляет блок программного кода или диаграммы Mermaid в виде аккуратной одноячеечной рамки."""
    table = doc.add_table(rows=1, cols=1)
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    table.autofit = False
    cell = table.cell(0, 0)
    cell.width = Mm(TEXT_WIDTH_MM)

    tcPr = cell._tc.get_or_add_tcPr()
    shading = parse_xml(f'<w:shd {nsdecls("w")} w:fill="{"F8F9FA" if lang != "mermaid" else "FFFFFF"}"/>')
    borders = parse_xml(
        f'<w:tcBorders {nsdecls("w")}>'
        '<w:top w:val="single" w:sz="6" w:space="0" w:color="BDBDBD"/>'
        '<w:left w:val="single" w:sz="6" w:space="0" w:color="BDBDBD"/>'
        '<w:bottom w:val="single" w:sz="6" w:space="0" w:color="BDBDBD"/>'
        '<w:right w:val="single" w:sz="6" w:space="0" w:color="BDBDBD"/>'
        "</w:tcBorders>"
    )
    margins = parse_xml(
        f'<w:tcMar {nsdecls("w")}>'
        '<w:top w:w="100" w:type="dxa"/>'
        '<w:bottom w:w="100" w:type="dxa"/>'
        '<w:left w:w="140" w:type="dxa"/>'
        '<w:right w:w="140" w:type="dxa"/>'
        "</w:tcMar>"
    )
    tcPr.append(shading)
    tcPr.append(borders)
    tcPr.append(margins)

    p = cell.paragraphs[0]
    p.paragraph_format.first_line_indent = Cm(0)
    p.paragraph_format.line_spacing = 1.05
    p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.LEFT
    p.paragraph_format.space_before = Pt(0)
    p.paragraph_format.space_after = Pt(0)

    if lang == "mermaid":
        header_run = p.add_run("[Диаграмма Mermaid — при финальной печати рекомендуется заменить экспортированным изображением]\n")
        set_run_font(header_run, BODY_FONT, 10.5, italic=True)
        code_run = p.add_run("\n".join(lines))
        set_run_font(code_run, CODE_FONT, 9.0)
    else:
        code_run = p.add_run("\n".join(lines))
        set_run_font(code_run, CODE_FONT, 10.0)

    spacer = doc.add_paragraph()
    spacer.paragraph_format.first_line_indent = Cm(0)
    spacer.paragraph_format.line_spacing = 1.0
    spacer.paragraph_format.space_before = Pt(0)
    spacer.paragraph_format.space_after = Pt(6)


def add_screenshot_placeholder(doc: Document, text: str) -> None:
    """Оформляет место для вставки скриншота в виде заметной рамки по ширине текста."""
    table = doc.add_table(rows=1, cols=1)
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    table.autofit = False
    cell = table.cell(0, 0)
    cell.width = Mm(TEXT_WIDTH_MM)
    cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER

    tcPr = cell._tc.get_or_add_tcPr()
    borders = parse_xml(
        f'<w:tcBorders {nsdecls("w")}>'
        '<w:top w:val="dashed" w:sz="8" w:space="0" w:color="757575"/>'
        '<w:left w:val="dashed" w:sz="8" w:space="0" w:color="757575"/>'
        '<w:bottom w:val="dashed" w:sz="8" w:space="0" w:color="757575"/>'
        '<w:right w:val="dashed" w:sz="8" w:space="0" w:color="757575"/>'
        "</w:tcBorders>"
    )
    margins = parse_xml(
        f'<w:tcMar {nsdecls("w")}>'
        '<w:top w:w="360" w:type="dxa"/>'
        '<w:bottom w:w="360" w:type="dxa"/>'
        '<w:left w:w="180" w:type="dxa"/>'
        '<w:right w:w="180" w:type="dxa"/>'
        "</w:tcMar>"
    )
    tcPr.append(borders)
    tcPr.append(margins)

    p = cell.paragraphs[0]
    p.paragraph_format.first_line_indent = Cm(0)
    p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.line_spacing = 1.15
    p.paragraph_format.space_before = Pt(0)
    p.paragraph_format.space_after = Pt(0)
    run = p.add_run(text)
    set_run_font(run, BODY_FONT, 12.0, italic=True)


def parse_md_table_row(line: str) -> list[str]:
    """Извлекает ячейки строки Markdown-таблицы."""
    stripped = line.strip()
    if stripped.startswith("|"):
        stripped = stripped[1:]
    if stripped.endswith("|"):
        stripped = stripped[:-1]
    return [cell.strip() for cell in stripped.split("|")]


def is_table_separator(line: str) -> bool:
    """Проверяет, является ли строка разделителем заголовка Markdown-таблицы."""
    cells = parse_md_table_row(line)
    return bool(cells) and all(re.fullmatch(r":?-{3,}:?", c) for c in cells)


def add_markdown_table(doc: Document, table_lines: list[str]) -> None:
    """Преобразует Markdown-таблицу в таблицу Word со шрифтом Times New Roman 12 пт."""
    header_cells = parse_md_table_row(table_lines[0])
    align_specs = parse_md_table_row(table_lines[1]) if len(table_lines) > 1 and is_table_separator(table_lines[1]) else []
    data_start = 2 if align_specs else 1
    body_rows = [parse_md_table_row(line) for line in table_lines[data_start:]]

    num_cols = len(header_cells)
    col_width = Mm(TEXT_WIDTH_MM / num_cols)

    table = doc.add_table(rows=1 + len(body_rows), cols=num_cols)
    table.style = "Table Grid"
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    table.autofit = False

    def get_col_align(col_idx: int) -> WD_ALIGN_PARAGRAPH:
        if col_idx < len(align_specs):
            spec = align_specs[col_idx]
            if spec.startswith(":") and spec.endswith(":"):
                return WD_ALIGN_PARAGRAPH.CENTER
            if spec.endswith(":"):
                return WD_ALIGN_PARAGRAPH.RIGHT
        return WD_ALIGN_PARAGRAPH.LEFT

    # Заголовок таблицы
    hdr_row = table.rows[0]
    trPr = hdr_row._tr.get_or_add_trPr()
    trPr.append(OxmlElement("w:tblHeader"))
    trPr.append(OxmlElement("w:cantSplit"))

    for col_idx, text in enumerate(header_cells):
        cell = hdr_row.cells[col_idx]
        cell.width = col_width
        cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
        cell._tc.get_or_add_tcPr().append(parse_xml(f'<w:shd {nsdecls("w")} w:fill="EFEFEF"/>'))
        p = cell.paragraphs[0]
        p.paragraph_format.first_line_indent = Cm(0)
        p.paragraph_format.line_spacing = 1.15
        p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.CENTER
        p.paragraph_format.space_before = Pt(2)
        p.paragraph_format.space_after = Pt(2)
        add_formatted_runs(p, text, size_pt=12.0, base_bold=True)

    # Строки данных
    for row_idx, row_values in enumerate(body_rows, start=1):
        row = table.rows[row_idx]
        row._tr.get_or_add_trPr().append(OxmlElement("w:cantSplit"))
        for col_idx in range(num_cols):
            val = row_values[col_idx] if col_idx < len(row_values) else ""
            cell = row.cells[col_idx]
            cell.width = col_width
            cell.vertical_alignment = WD_ALIGN_VERTICAL.TOP
            p = cell.paragraphs[0]
            p.paragraph_format.first_line_indent = Cm(0)
            p.paragraph_format.line_spacing = 1.15
            p.paragraph_format.alignment = get_col_align(col_idx)
            p.paragraph_format.space_before = Pt(2)
            p.paragraph_format.space_after = Pt(2)
            add_formatted_runs(p, val, size_pt=12.0)

    spacer = doc.add_paragraph()
    spacer.paragraph_format.first_line_indent = Cm(0)
    spacer.paragraph_format.line_spacing = 1.0
    spacer.paragraph_format.space_before = Pt(0)
    spacer.paragraph_format.space_after = Pt(6)


def strip_md_inline(text: str) -> str:
    """Удаляет обратные кавычки и маркеры жирного/курсивного начертания из заголовков."""
    text = re.sub(r"`([^`]+)`", r"\1", text)
    text = re.sub(r"\*\*([^*]+)\*\*", r"\1", text)
    return text


def extract_toc_entries(markdown_texts: list[str]) -> list[tuple[int, str]]:
    """Собирает заголовки 1-го и 2-го уровней для оглавления."""
    entries: list[tuple[int, str]] = []
    for text in markdown_texts:
        in_code = False
        for raw_line in text.splitlines():
            line = raw_line.strip()
            if line.startswith("```"):
                in_code = not in_code
                continue
            if in_code:
                continue
            if line.startswith("# "):
                entries.append((1, strip_md_inline(line[2:].strip().rstrip("."))))
            elif line.startswith("## "):
                entries.append((2, strip_md_inline(line[3:].strip().rstrip("."))))
    return entries


def append_markdown_to_doc(doc: Document, md_text: str, diagram_counter: list[int] | None = None) -> None:
    """Построчно преобразует Markdown-раздел в элементы документа Word."""
    if diagram_counter is None:
        diagram_counter = [0]
    lines = md_text.splitlines()
    i = 0
    n = len(lines)

    while i < n:
        raw_line = lines[i]
        stripped = raw_line.strip()

        if not stripped or stripped == "---":
            i += 1
            continue

        # Кодовые и Mermaid-блоки
        if stripped.startswith("```"):
            lang = stripped[3:].strip().lower()
            i += 1
            code_lines: list[str] = []
            while i < n and not lines[i].strip().startswith("```"):
                code_lines.append(lines[i])
                i += 1
            i += 1  # пропуск закрывающих ```
            if lang == "mermaid":
                diagram_counter[0] += 1
                add_mermaid_diagram(doc, code_lines, diagram_counter[0])
            else:
                add_code_block(doc, code_lines, lang)
            continue

        # Заголовки H1, H2, H3
        if stripped.startswith("# "):
            title = strip_md_inline(stripped[2:].strip().rstrip("."))
            p = doc.add_heading(title, level=1)
            for run in p.runs:
                set_run_font(run, BODY_FONT, 14.0, bold=True)
            i += 1
            continue

        if stripped.startswith("## "):
            title = strip_md_inline(stripped[3:].strip().rstrip("."))
            p = doc.add_heading(title, level=2)
            for run in p.runs:
                set_run_font(run, BODY_FONT, 14.0, bold=True)
            i += 1
            continue

        if stripped.startswith("### "):
            title = strip_md_inline(stripped[4:].strip().rstrip("."))
            p = doc.add_heading(title, level=3)
            for run in p.runs:
                set_run_font(run, BODY_FONT, 14.0, bold=True)
            i += 1
            continue

        # Таблицы Markdown
        if stripped.startswith("|") and "|" in stripped[1:]:
            table_lines: list[str] = []
            while i < n and lines[i].strip().startswith("|"):
                table_lines.append(lines[i])
                i += 1
            add_markdown_table(doc, table_lines)
            continue

        # Место для вставки скриншота
        if stripped.startswith("`[Место для вставки скриншота:") and stripped.endswith("]`"):
            add_screenshot_placeholder(doc, stripped[1:-1])
            i += 1
            continue

        # Подпись под рисунком
        if re.match(r"^Рисунок\s+\d+\s+[—-]", stripped):
            p = doc.add_paragraph()
            p.paragraph_format.first_line_indent = Cm(0)
            p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.CENTER
            p.paragraph_format.line_spacing = 1.5
            p.paragraph_format.space_before = Pt(4)
            p.paragraph_format.space_after = Pt(8)
            add_formatted_runs(p, stripped, size_pt=14.0)
            i += 1
            continue

        # Заголовок над таблицей или листингом
        if re.match(r"^(Таблица\s+\d+(\.\d+)?|Листинг\s+\d+)\s+[—-]", stripped):
            p = doc.add_paragraph()
            p.paragraph_format.first_line_indent = Cm(0)
            p.paragraph_format.alignment = WD_ALIGN_PARAGRAPH.LEFT
            p.paragraph_format.line_spacing = 1.5
            p.paragraph_format.keep_with_next = True
            p.paragraph_format.space_before = Pt(8)
            p.paragraph_format.space_after = Pt(4)
            add_formatted_runs(p, stripped, size_pt=14.0)
            i += 1
            continue

        # Маркированный список
        if stripped.startswith("* ") or stripped.startswith("- "):
            item_text = "• " + stripped[2:].strip()
            p = doc.add_paragraph()
            add_formatted_runs(p, item_text, size_pt=14.0)
            i += 1
            continue

        # Нумерованный список / список литературы
        if re.match(r"^\d+\.\s+", stripped):
            p = doc.add_paragraph()
            add_formatted_runs(p, stripped, size_pt=14.0)
            i += 1
            continue

        # Обычный абзац (соединяем перенесённые строки одного абзаца при наличии)
        para_parts = [stripped]
        i += 1
        while i < n:
            nxt = lines[i].strip()
            if (
                not nxt
                or nxt == "---"
                or nxt.startswith("#")
                or nxt.startswith("```")
                or nxt.startswith("|")
                or nxt.startswith("* ")
                or nxt.startswith("- ")
                or re.match(r"^\d+\.\s+", nxt)
                or re.match(r"^(Рисунок|Таблица|Листинг)\s+\d+", nxt)
                or nxt.startswith("`[Место для вставки скриншота:")
            ):
                break
            para_parts.append(nxt)
            i += 1

        p = doc.add_paragraph()
        add_formatted_runs(p, " ".join(para_parts), size_pt=14.0)


def build_standalone_task_doc() -> None:
    """Создаёт отдельный документ с заполненным заданием на курсовой проект."""
    task_doc = Document()
    configure_page_setup(task_doc.sections[0])
    configure_styles(task_doc)
    build_task_page(task_doc)
    task_doc.save(TASK_OUTPUT_FILE)
    print(f"Created: {TASK_OUTPUT_FILE}")


def main() -> None:
    md_contents = [path.read_text(encoding="utf-8") for path in INPUT_FILES]
    toc_entries = extract_toc_entries(md_contents)

    doc = Document()
    configure_page_setup(doc.sections[0])
    configure_styles(doc)
    enable_auto_update_fields(doc)

    # Раздел 1: Титульный лист и Задание (без отображаемых номеров страниц, но в общей нумерации)
    build_title_and_task_pages(doc)

    # Раздел 2: Оглавление и основной текст (нумерация в правом верхнем углу с 3-й страницы)
    sec2 = doc.add_section(WD_SECTION.NEW_PAGE)
    configure_page_setup(sec2)
    add_page_number_header(sec2)

    build_toc_page(doc, toc_entries)

    diagram_counter = [0]
    for md_text in md_contents:
        append_markdown_to_doc(doc, md_text, diagram_counter)

    doc.save(OUTPUT_FILE)
    print(f"Created: {OUTPUT_FILE}")
    print(f"Paragraphs: {len(doc.paragraphs)}, Tables: {len(doc.tables)}, Sections: {len(doc.sections)}")

    build_standalone_task_doc()


if __name__ == "__main__":
    main()
