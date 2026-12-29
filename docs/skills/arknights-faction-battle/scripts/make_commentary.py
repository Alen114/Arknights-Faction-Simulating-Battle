"""Render authored Chinese guide pages to timed SRT, transparent PNGs or silent video."""
import argparse
from fractions import Fraction
import json
import math
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile


def load(path):
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    if not isinstance(data, dict) or not isinstance(data.get("pages"), list) or not data["pages"]:
        raise ValueError("需要含非空 pages 的对象。旧版数组放入 pages，另填 canvas 和 fps。")
    data.setdefault("fade", 0.4)
    data.setdefault("hold", 5)
    fps = Fraction(str(data["fps"]))
    if not 1 <= fps <= 240:
        raise ValueError("fps 应在 1 到 240 之间")
    fade, hold = (round(fps * Fraction(str(data[k]))) for k in ("fade", "hold"))
    if fade < 1 or hold < 1:
        raise ValueError("淡入、停留和淡出各需至少一帧")
    for i, page in enumerate(data["pages"], 1):
        lines = page.get("text") if isinstance(page, dict) else None
        if not isinstance(lines, list) or not 1 <= len(lines) <= 2:
            raise ValueError(f"第 {i} 页 text 需要一或两行文字")
        for line in lines:
            if not isinstance(line, str) or not line.strip() or len(line.splitlines()) != 1 or "\n" in line or "\r" in line:
                raise ValueError(f"第 {i} 页含空白行或内嵌换行")
            if len(line) > 15:
                print(f"第 {i} 页有超过 15 字的长行，建议精简", file=sys.stderr)
    return data, fps, fade, hold


def subtitles(pages, fps, fade, hold):
    def timestamp(frame):
        seconds, ms = divmod(round(frame * 1000 / fps), 1000)
        minutes, sec = divmod(seconds, 60)
        hour, minute = divmod(minutes, 60)
        return f"{hour:02}:{minute:02}:{sec:02},{ms:03}"

    blocks = []
    for i, page in enumerate(pages):
        first = i * (2 * fade + hold) + fade
        span = f"{timestamp(first)} --> {timestamp(first + hold)}"
        blocks.append("\n".join([str(i + 1), span, *page["text"]]))
    return "\n\n".join(blocks) + "\n"


def render(data, page, font_path):
    from PIL import Image, ImageDraw, ImageFilter, ImageFont

    w, h = data["canvas"]
    if not all(type(n) is int and n > 0 and n % 2 == 0 for n in (w, h)):
        raise ValueError("canvas 宽、高应为正偶数")

    def point(p):
        x, y = p
        if not (type(x) is int and type(y) is int and 0 <= x < w and 0 <= y < h):
            raise ValueError(f"坐标应为画布内整数像素 {p}")
        return x, y

    def rect(box):
        x, y = point(box[:2])
        x2, y2 = point(box[2:])
        if x >= x2 or y >= y2:
            raise ValueError(f"矩形应按左上、右下填写 {box}")
        return x, y, x2, y2

    cx, cy = point(page.get("center", data.get("center", [w // 2, round(h * .473)])))
    text = page["text"]
    size = round(h * .05)
    while size >= max(8, round(h * .034)):
        font = ImageFont.truetype(str(font_path), size)
        bounds = [font.getbbox(line) for line in text]
        width = max(b[2] - b[0] for b in bounds)
        if width <= min(w * .45, 2 * min(cx, w - cx) - 8):
            break
        size -= 1
    else:
        raise ValueError("文字放不下，请精简或调整 center")
    step = round(size * 1.16)
    if min(cy, h - cy) < step * len(text) / 2 + 4:
        raise ValueError("文字离上下边缘太近")

    # Work in final-frame coordinates. Only the lines and frames are supersampled.
    stroke = max(2, round(h * .0056))
    boxes = [rect(b) for b in page.get("boxes", [])]
    lines = [[point(p) for p in line] for line in page.get("lines", [])]
    colors = data.get("colors", {})
    side = page.get("side")
    if side not in (None, "L", "R"):
        raise ValueError("side 只接受 L 或 R")
    graphic = Image.new("RGBA", (2 * w, 2 * h))
    draw = ImageDraw.Draw(graphic)
    for color, weight in [((9, 16, 27, 92), stroke + 2), ("white", stroke)]:
        for box in boxes:
            draw.rectangle(tuple(n * 2 for n in box), outline=color, width=weight * 2)
        for line in lines:
            if len(line) < 2 or line[-1] == line[-2]:
                raise ValueError("折线需要至少两个点，末段长度不能为零")
            draw.line([(2 * x, 2 * y) for x, y in line], color, weight * 2, joint="curve")
    for line in lines:
        a, b = line[-2:]
        ratio = min(1, stroke * 2.8 / math.dist(a, b))
        start = tuple(round(2 * (y + (x - y) * ratio)) for x, y in zip(a, b))
        tip = colors.get(side or ("L" if line[0][0] < w / 2 else "R"), "white")
        draw.line([start, (2 * b[0], 2 * b[1])], tip, stroke * 2)
    for box in page.get("gaps", []):
        draw.rectangle(tuple(n * 2 for n in rect(box)), fill=(0, 0, 0, 0))
    layer = graphic.resize((w, h), Image.Resampling.LANCZOS)

    shade = Image.new("L", (w, h))
    rx, ry = round(width / 2 + 1.6 * size), round(.55 * step * len(text) + size * .5)
    ImageDraw.Draw(shade).ellipse((cx - rx, cy - ry, cx + rx, cy + ry), fill=86)
    halo = Image.new("RGBA", (w, h), (11, 19, 30))
    halo.putalpha(shade.filter(ImageFilter.GaussianBlur(size * .57)))
    halo.alpha_composite(layer)
    ink = Image.new("L", (w, h))
    for i, (line, (l, t, r, b)) in enumerate(zip(text, bounds)):
        y = cy + (i - (len(text) - 1) / 2) * step
        ImageDraw.Draw(ink).text((round(cx - (l+r)/2), round(y - (t+b)/2)), line, 255, font)
    shadow = Image.new("RGBA", (w, h), (12, 18, 25))
    shadow.putalpha(ink.filter(ImageFilter.GaussianBlur(stroke * .72)))
    halo.alpha_composite(shadow, (0, max(1, stroke // 2)))
    halo.paste("white", (0, 0, w, h), ink)
    return halo

def video(args, data, fps, fade, hold):
    def ff(*params):
        cmd = [args.ffmpeg, "-nostdin", "-loglevel", "error", "-xerror", "-n", *map(str, params)]
        return subprocess.run(cmd, check=True, stdout=subprocess.PIPE).stdout

    count = len(data["pages"])
    frames = 2 * fade + hold
    total = frames * count
    movie = args.out / "Guide.mov"
    # The first fade-out frame still has full opacity. The last frame must be clear.
    vf = (f"format=rgba,fade=in:s=0:n={fade}:alpha=1,"
          f"fade=out:s={fade+hold-1}:n={fade}:alpha=1,"
          "scale=out_color_matrix=bt709,format=yuva444p10le")
    with tempfile.TemporaryDirectory(dir=args.out) as tmp:
        parts = []
        for i in range(1, count + 1):
            part = Path(tmp) / f"{i:02}.mov"
            ff("-filter_threads", 4, "-framerate", fps, "-loop", 1,
               "-i", args.out / "Pages" / f"{i:02}.png", "-vf", vf, "-frames:v", frames,
               "-an", "-c:v", "prores_ks", "-threads", 4, "-profile:v", 4, "-alpha_bits", 16,
               "-qscale:v", 6, "-colorspace", "bt709", "-color_primaries", "bt709",
               "-color_trc", "iec61966-2-1", "-video_track_timescale", fps.numerator, part)
            parts.append(f"file '{part.name}'\n")
        listing = Path(tmp) / "pages.ffconcat"
        listing.write_text("".join(parts), encoding="ascii")
        ff("-f", "concat", "-safe", 1, "-i", listing, "-an", "-c:v", "copy",
           "-video_track_timescale", fps.numerator, "-movflags", "+faststart", movie)

    # Decode every alpha plane. Detect dropped frames, opaque backgrounds and bad cuts.
    pixels = 128 * 72
    # 8-bit resampling can dither zero to one. Read native 16-bit alpha instead.
    fmt = "gray16le" if sys.byteorder == "little" else "gray16be"
    raw = memoryview(ff("-threads", 4, "-i", movie, "-vf", "alphaextract,scale=128:72:flags=area",
                        "-fps_mode", "passthrough", "-pix_fmt", fmt, "-f", "rawvideo", "pipe:1")).cast("H")
    if len(raw) != total * pixels:
        raise ValueError(f"透明轨帧数不符，应有 {total} 帧，读到 {len(raw)//pixels} 帧")
    sums = [sum(raw[k:k+pixels]) for k in range(0, len(raw), pixels)]
    for i in range(count):
        seq = sums[i*frames:(i+1)*frames]
        full = seq[fade:fade+hold]
        if (seq[0] or seq[-1] or not full[0] or max(full) != min(full)
                or seq[:fade+1] != sorted(set(seq[:fade+1]))
                or seq[-fade-1:] != sorted(set(seq[-fade-1:]), reverse=True)):
            raise ValueError(f"第 {i+1} 页透明度异常，首、稳、尾采样和为 {seq[0]}, {full[0]}, {seq[-1]}")
    print(f"Guide.mov 已逐帧核对 Alpha，共 {total} 帧")
    if args.footage:
        w, h = data["canvas"]
        crop = f"crop={args.crop}:exact=1," if args.crop else ""
        stack = (f"[0:v]setpts=PTS-STARTPTS,fps={fps},{crop}"
                 f"scale={w}:{h}:force_original_aspect_ratio=decrease,format=yuv444p,"
                 f"pad={w}:{h}:(ow-iw)/2:(oh-ih)/2,setsar=1[bg];"
                 "[1:v]format=yuva444p[fg];[bg][fg]overlay=shortest=1:format=yuv444,format=yuv420p[v]")
        log = ff("-progress", "pipe:1", "-filter_complex_threads", 4,
                 "-ss", args.start, "-i", args.footage.resolve(), "-i", movie,
                 "-filter_complex", stack, "-map", "[v]", "-an", "-frames:v", total,
                 "-c:v", "libx264", "-threads", 4, "-preset", "veryfast", "-crf", 16,
                 "-movflags", "+faststart", args.out / "Preview.mp4")
        actual = re.findall(rb"(?m)^frame=(\d+)", log)
        if not actual or int(actual[-1]) != total:
            raise ValueError("预览帧数不足，请核对录像长度、起点和剪辑版本")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("config", type=Path, help="含 pages 的 UTF-8 JSON")
    parser.add_argument("--out", type=Path, required=True, help="新的版本目录，拒绝覆盖")
    parser.add_argument("--stage", choices=["srt", "pages", "video"], default="srt")
    parser.add_argument("--font", type=Path, default=Path("LocalAssets/Fonts/SourceHanSansCN-Heavy.otf"))
    parser.add_argument("--ffmpeg", default=os.getenv("FFMPEG") or "ffmpeg")
    parser.add_argument("--footage", type=Path, help="本地原片，仅用于静音预览")
    parser.add_argument("--start", type=float, default=0, help="预览原片起点秒数")
    parser.add_argument("--crop", help="预览原片裁切 W:H:X:Y，先裁切再等比适配画布")
    args = parser.parse_args()
    if args.footage and (args.stage != "video" or not args.footage.is_file()):
        parser.error("--footage 需要 --stage video 和存在的本地原片")
    if (args.start or args.crop is not None) and not args.footage:
        parser.error("--start 和 --crop 只用于带原片的预览")
    if not math.isfinite(args.start) or args.start < 0:
        parser.error("起点应为非负秒数")
    if args.crop is not None and not re.fullmatch(r"[1-9]\d*:[1-9]\d*:\d+:\d+", args.crop):
        parser.error("裁切参数应为 W:H:X:Y 整数像素")
    data, fps, fade, hold = load(args.config)
    if args.stage != "srt" and not args.font.is_file():
        parser.error("未找到字体，请提供 --font")
    pages = data["pages"]
    args.out.mkdir(parents=True, exist_ok=False)
    (args.out / "guide.json").write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    (args.out / "Guide.srt").write_text(subtitles(pages, fps, fade, hold), encoding="utf-8-sig")
    print(f"{len(pages)} 页，{fps} fps，每页 {fade}+{hold}+{fade} 帧，"
          f"共 {float(len(pages)*(2*fade+hold)/fps):.3f} 秒")
    if args.stage != "srt":
        (args.out / "Pages").mkdir()
        for i, page in enumerate(pages, 1):
            try:
                layer = render(data, page, args.font)
                layer.save(args.out / "Pages" / f"{i:02}.png")
            except (ValueError, KeyError, TypeError) as exc:
                raise ValueError(f"第 {i} 页无法排版，检查坐标、文字与颜色 {exc}") from exc
    if args.stage == "video":
        video(args, data, fps, fade, hold)
    print(f"完成 {args.out}")


if __name__ == "__main__":
    try:
        main()
    except FileExistsError as exc:
        sys.exit(f"已有目录，改用新版本路径 {exc.filename}")
    except ImportError:
        sys.exit("图文页面需要 Pillow 9.1+")
    except subprocess.CalledProcessError as exc:
        sys.exit(f"FFmpeg 失败，退出码 {exc.returncode}，检查上方日志。不要使用未完成的输出。")
    except (ValueError, KeyError, OSError, TypeError, ZeroDivisionError) as exc:
        sys.exit(f"制作中止，请检查文件、配置和依赖 {exc}")
