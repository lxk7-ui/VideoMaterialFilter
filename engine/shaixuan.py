# -*- coding: utf-8 -*-
"""
Bxe（视频素材筛选）识别引擎
检查文件夹里的视频：画面里有抖音号/抖音水印、画面字幕写了价格、语音里说了价格，
就挪到「已筛掉」文件夹，并在「筛选记录.csv」里写明原因和出现的时间点。

界面在 Bxe.exe 里，这个文件只负责识别。窗口程序这样启动它：
    python shaixuan.py --worker -      任务参数放在环境变量 SUCAI_JOB 里（JSON）
识别进程把进度一行一行写到标准输出，每行是「类型<Tab>内容」：
    LOG 文字 / QUEUE {"todo":n} / FILE 相对路径 / PROG {"stage":"画面","pct":37}
    RESULT {...} / DONE 相对路径 / IDLE {"stop_in":秒,"downloading":n} / FAIL 原因
RESULT 里带 "memo": true 的，是按「筛选记忆」处理的（历史通过，这次没有真的查）。
IDLE：都查完了，在等新视频。stop_in 是再过几秒没有动静就自动停止（-1 = 不自动停止），
downloading 是文件夹里正在下载的文件个数。
"""
import os
import sys

# 这两行必须在加载识别组件之前：
# 识别组件里有两套一样的运算库，Windows 上同时加载会直接闪退
os.environ.setdefault('KMP_DUPLICATE_LIB_OK', 'TRUE')
# 换别的语音模型时才会联网下载，国内走镜像
os.environ.setdefault('HF_ENDPOINT', 'https://hf-mirror.com')
os.environ.setdefault('HF_HUB_DISABLE_SYMLINKS_WARNING', '1')
# 新版下载组件默认走另一套下载服务器，会绕开国内镜像导致下不动，关掉
os.environ.setdefault('HF_HUB_DISABLE_XET', '1')

import re
import csv
import io
import errno
import json
import math
import time
import queue
import hashlib
import shutil
import threading
import traceback
import unicodedata
import configparser
from datetime import datetime

APP_DIR = os.path.dirname(os.path.abspath(__file__))
# 运行环境和语音模型所在的文件夹（窗口程序会设好）。没设的话（直接运行这个文件）按软件包的样子找：
# 本文件在 runtime\app，模型在 runtime\models；不然会以为没带模型，又去下载一份到别处
_PKG_HOME = os.path.dirname(APP_DIR)
HOME_DIR = os.environ.get('SUCAI_HOME') or (
    _PKG_HOME if os.path.isdir(os.path.join(_PKG_HOME, 'models')) else APP_DIR)
# 设置和运行日志放在软件根目录，和 Bxe.exe 在一起
DATA_DIR = os.environ.get('SUCAI_DATA') or APP_DIR
CONFIG_PATH = os.path.join(DATA_DIR, '设置.ini')
LOG_PATH = os.path.join(DATA_DIR, '运行日志.txt')
MEMORY_PATH = os.path.join(DATA_DIR, '筛选记忆.txt')
MODEL_DIR = os.path.join(HOME_DIR, 'models')
VIDEO_EXT = ('.mp4', '.mov', '.webm', '.m4v', '.mkv', '.flv')
# 浏览器、下载软件边下边写的临时文件：这些文件在变大，说明还在下载，先不自动停止。
# .crswap：浏览器直接往选好的文件夹里存（插件的「存到指定文件夹」）时，先建一个空的「视频名.mp4」，
# 内容写在「视频名.mp4.crswap」里，下完才换过去；火狐也是空的「视频名.mp4」加「视频名.mp4.part」
DOWNLOAD_EXT = ('.crdownload', '.crswap', '.part', '.partial', '.download', '.downloading', '.tmp', '.xltd',
                '.td', '.aria2', '.!ut', '.!qb', '.opdownload', '.bc!', '.fdmdownload')
# 空文件一直没动静多久就先不等它（还会再查：它一变就重新看）。开发测试时可以改短
EMPTY_WAIT = float(os.environ.get('SUCAI_EMPTY_WAIT') or 60)
REJECT_DIR = '已筛掉'
REPORT_NAME = '筛选记录.csv'
REPORT_HEAD = ['检查时间', '文件', '结果', '原因', '命中内容', '出现位置']

DEFAULT_INI = """; Bxe 设置。一般在软件里点「筛选规则」改就行，也可以直接改这个文件。
; 多个词用英文逗号隔开。

[画面]
; 画面里出现这些字就筛掉（抖音水印、抖音号）
抖音关键词 = 抖音号,抖音ID,抖音,douyin
; 画面里出现「@用户名」也算抖音号：是 / 否
查@用户名 = 是
; 每隔几秒看一帧画面。越小越仔细，也越慢
间隔秒数 = 1
; 文字识别的可信度门槛，0~1。越高越不容易误判，但也可能漏掉
可信度 = 0.6

[价格]
; 画面字幕和语音里出现这些词，就算说了价格
; 「¥19.9」「9.9元」「九块九」「十九块钱」「只要39.9」这类说法程序会自动识别，不用写在这里
价格关键词 = 价格,价钱,到手价,券后,原价,现价,售价,特价,秒杀价,活动价,优惠价,多少钱,几块钱

[排除]
; 关键词碰巧是这些词的一部分时不算（抖音关键词、价格关键词都管）。
; 比如写了「价值」，「实现价值」「独特价值」里的现价、特价就不算价格
排除词 = 价值,券后面

[AI判断]
; 命中关键词以后，把整句话交给 AI 看这个词在这里是不是那个意思，不是就不算（比如「秒杀全场」不是价格）：是 / 否
; 要先在软件「筛选规则」里填好密钥（加密存在「AI密钥.dat」里，不写在这个文件）。没填、连不上时照关键词规则筛
开启 = 否
; OpenAI 兼容的接口地址和模型名，默认用 DeepSeek
接口地址 = https://api.deepseek.com
模型 = deepseek-flash

[语音]
; 语音识别模型：tiny / base / small / medium。越大越准，也越慢
; 软件里已经带了 small；换成别的，先在软件里点「模型下载」下载好
模型 = small
; 语音里说到上面的抖音关键词也筛掉：是 / 否
也查抖音关键词 = 否

[其他]
; 找到一个问题就不再往下查（快很多）：是 / 否
找到就停 = 是
; 勾了「自动检查新下载的视频」和「查完自动停止」时：查完以后等几分钟，
; 这段时间里没有新视频、也没有正在下载的，就自动停止
查完等几分钟 = 2
"""


# ---------------------------------------------------------------- 设置
def _split_words(s):
    return [w.strip() for w in re.split(r'[,，、;；\n]', s or '') if w.strip()]


def _yes(s):
    return str(s).strip() in ('是', '1', 'true', 'True', 'yes', '开')


def _num(s, default):
    try:
        v = float(str(s).strip())
    except (TypeError, ValueError):
        return default
    return v if math.isfinite(v) else default   # 「nan」「inf」当没填


class Config:
    def __init__(self):
        if not os.path.exists(CONFIG_PATH):
            try:
                with open(CONFIG_PATH, 'w', encoding='utf-8-sig') as f:
                    f.write(DEFAULT_INI)
            except OSError:
                pass
        # strict=False：手改设置时同一项写了两遍，用后面那个（和窗口里一样），不会整个文件都不认
        cp = configparser.ConfigParser(interpolation=None, strict=False)
        cp.optionxform = str
        cp.read_string(DEFAULT_INI)
        for enc in ('utf-8-sig', 'gbk'):  # 用记事本另存为 ANSI 也能读
            try:
                with open(CONFIG_PATH, encoding=enc) as f:
                    cp.read_string(f.read())
                break
            except (OSError, UnicodeDecodeError, configparser.Error):
                continue

        self.douyin_words = [norm(w).lower() for w in _split_words(cp.get('画面', '抖音关键词'))]
        self.check_at = _yes(cp.get('画面', '查@用户名'))
        self.interval = min(30.0, max(0.2, _num(cp.get('画面', '间隔秒数'), 1.0)))   # 和窗口里能填的一样
        self.min_score = min(0.99, max(0.0, _num(cp.get('画面', '可信度'), 0.6)))
        self.price_words = [norm(w) for w in _split_words(cp.get('价格', '价格关键词'))]
        self.ignore_words = [norm(w) for w in _split_words(cp.get('排除', '排除词'))]
        self.model = (cp.get('语音', '模型') or 'small').strip()
        self.audio_douyin = _yes(cp.get('语音', '也查抖音关键词'))
        self.stop_early = _yes(cp.get('其他', '找到就停'))
        self.idle_minutes = min(240.0, max(0.0, _num(cp.get('其他', '查完等几分钟'), 2.0)))
        self.ai_on = _yes(cp.get('AI判断', '开启'))
        self.ai_url = (cp.get('AI判断', '接口地址') or '').strip() or 'https://api.deepseek.com'
        self.ai_model = (cp.get('AI判断', '模型') or '').strip() or 'deepseek-flash'
        self.judge = None   # 筛选时按上面三项建（make_judge）


# ---------------------------------------------------------------- 文字判断
# 繁体常见字转简体（语音识别偶尔会出繁体）
_T2S_PAIRS = ('價价 塊块 錢钱 圓圆 現现 優优 殺杀 動动 幾几 號号 後后 億亿 萬万 兩两 點点 減减 僅仅 隻只 購购 買买 '
              '賣卖 單单 郵邮 費费 貨货 個个 這这 來来 為为 門门 條条 雙双 贈赠 實实 寶宝 車车 黃黄 搶抢 劵券')
T2S = str.maketrans(''.join(p[0] for p in _T2S_PAIRS.split()), ''.join(p[1] for p in _T2S_PAIRS.split()))


def norm(t):
    t = unicodedata.normalize('NFKC', t or '').translate(T2S)  # 全角数字、￥ 转成普通写法
    return re.sub(r'\s+', '', t)


_C = '[零一二两三四五六七八九十百千万]'
_NOT_PRICE = '(?![旦素宵件头状气]|复始)'  # 元旦、元素、一块头、一元复始、元气……不是价格
_ABOUT = '[多来余几]?'                  # 一百多块、二十来块、十几块
# 「块」当「个」讲：100块积木、1000块拼图、20块装、十二块腹肌。只看「块」后面紧跟着的东西，
# 「块钱」不受影响；后面跟的是能当价格读的（20块地摊货、20块蛋糕）不放进来
_NOT_PIECE = ('(?!(?<=块)(?:装|腹肌|肌肉|积木|拼图|瓷砖|砖|石头|玻璃|木板|木头|地板|地砖|磁铁|磁贴|'
              '毛巾|香皂|肥皂|电池|屏幕|巧克力|饼干|橡皮|手表|奖牌|金牌|拼板))')
# 「只要39.9」「到手39.9」：这些词后面跟着数，没写「元」也是价格。
# 数后面紧跟着天、件、%、折这类的不算（到手3天、直降50%、拍下2件、秒杀1000单）
_TRIGGER = ('(?:只要|只需|仅需|仅要|仅售|只卖|才卖|才要|低至|直降|立减|到手|秒杀|拍下|折后|'
            '一口价|惊爆价|福利价|包邮价|特惠价|团购价|直播价)')
_NOT_AMOUNT = ('(?![\\d.]|%s|\\s?(?:%%|折|倍|天|日|号|周|月|年|小时|分钟|分|秒|次|单|件|个|只|条|包|盒|瓶|袋|片|张|'
               '双|对|套|支|根|斤|克|千克|公斤|吨|米|厘米|毫米|升|毫升|cm|mm|ml|kg|g|岁|人|台|款|种|层|位|寸|度|期|集|'
               '颗|粒|步|下|遍|份|箱|口|节|元|块|毛|角))' % _C)
PRICE_PATTERNS = [re.compile(p) for p in [
    r'¥\s?\d',                                                    # ¥19.9
    r'\d+(?:\.\d+)?\s?%s\s?(?:元|圆)' % _ABOUT + _NOT_PRICE,       # 9.9元、100多元
    r'\d+(?:\.\d+)?\s?%s\s?块钱' % _ABOUT,                         # 19块钱、100多块钱
    r'\d+\.\d+\s?块',                                              # 9.9块（带小数的「块」都是钱）
    r'\d{2,}\s?%s\s?块' % _ABOUT + _NOT_PRICE + _NOT_PIECE,        # 19块、100多块
    r'(?:\d|%s)\s?块\s?(?:\d|%s)(?!\s?块)' % (_C, _C),              # 九块九、19块9（排除「一块一块」）
    r'%s{2,}\s?%s\s?(?:元|块钱|块)' % (_C, _ABOUT) + _NOT_PRICE + _NOT_PIECE,   # 十九块、二十元、一百多块钱
    r'%s\s?%s\s?(?:元|块钱)' % (_C, _ABOUT) + _NOT_PRICE,           # 九块钱、五元、十几块钱
    r'%s+点%s+\s?(?:元|块钱|块)' % (_C, _C),                        # 三十九点九元
    r'(?:\d|%s)\s?毛\s?(?:钱|\d|%s)' % (_C, _C),                     # 九毛九、五毛钱
    r'\d+\.\d{1,2}\s?/\s?(?:件|个|盒|包|瓶|袋|只|条|斤|箱|套|双|支|份|kg|g)',   # 9.9/件
    _TRIGGER + r'\s?¥?\s?(?:\d+(?:\.\d+)?|%s{2,}(?:点%s+)?)' % (_C, _C) + _NOT_AMOUNT,  # 只要39.9、低至十九
]]
# @用户名；前面紧挨着字母数字的是邮箱（kefu@qq.com），不算
AT_PATTERN = re.compile(r'(?<![A-Za-z0-9._%+\-])@[\w一-鿿]{2,}')
# 「抖」字没认出来也算：「?音号：dy123456」
DOUYIN_PATTERNS = [re.compile(r'音号:?[A-Za-z0-9_.\-]{5,}')]
# 语音识别常把「块」听成「快」（九快九、十九快钱）
_SPEECH_FIX = re.compile(r'(?<=[\d零一二两三四五六七八九十百千万])快')


def norm_speech(t):
    return _SPEECH_FIX.sub('块', norm(t))


def _sure(confs, a, b, need):
    """命中的这几个字，文字识别认得有没有把握。confs 是每个字的把握；语音识别没有（None），不看"""
    if confs is None:
        return True
    vals = [c for c in confs[a:b] if c is not None]
    return not vals or sum(vals) / len(vals) >= need


def _ignored(text, a, b, ignore):
    """命中的 text[a:b] 其实是别的词的一部分：有个排除词在这里出现，和命中的字重叠、又比它多出字来
    （「实现价值」里的「现价」：排除词「价值」占了「价」，还多出「值」）。
    整个落在命中里面的排除词不管，免得把关键词本身排除掉"""
    for w in ignore:
        n = len(w)
        i = text.find(w, max(0, a - n + 1))
        while 0 <= i < b:
            if i < a or i + n > b:
                return True
            i = text.find(w, i + 1)
    return False


def _hits(text, confs, need, words, patterns, ignore=()):
    """够把握、又不是别的词一部分的命中，按顺序一个个给出：先关键词，再写法。(命中的字, 起, 止, 是不是关键词)"""
    for w in words:
        if not w:
            continue
        i = text.find(w)
        while i >= 0:
            if _sure(confs, i, i + len(w), need) and not _ignored(text, i, i + len(w), ignore):
                yield w, i, i + len(w), True
            i = text.find(w, i + 1)
    for p in patterns:
        for m in p.finditer(text):
            if _sure(confs, m.start(), m.end(), need) and not _ignored(text, m.start(), m.end(), ignore):
                yield m.group(), m.start(), m.end(), False


def _first(text, confs, need, words, patterns, ignore=()):
    """第一个够把握、又不是别的词一部分的命中：先找关键词，再找写法"""
    for hit, _, _, _ in _hits(text, confs, need, words, patterns, ignore):
        return hit
    return None


def _ignore_words(cfg, low=False):
    words = getattr(cfg, 'ignore_words', ())   # 旧的测试脚本自己拼的设置里没有这一项
    return [w.lower() for w in words] if low else words


# 「抖音」只是提到这个平台（抖音同款、抖音很火），不是抖音号、也不是水印。抖音号、抖音ID、@用户名 照样算
DOUYIN_MENTIONS = ['抖音同款', '抖音爆款', '抖音热卖', '抖音热销', '抖音很火', '抖音超火', '抖音爆火', '抖音大火',
                   '抖音网红', '抖音热门', '抖音热榜', '抖音刷到', '刷抖音']


def _judged(kind, hits, text, cfg):
    """命中再交给词义判断（筛选规则里开了「AI 判断词义」才有）：判断这里不是那个意思的跳过，接着看下一个"""
    judge = getattr(cfg, 'judge', None)
    for hit, a, b, _ in hits:
        if judge is None or judge.counts(kind, hit, text, a, b):
            return hit
    return None


def find_douyin(text, cfg, confs=None):
    low = ''.join(c.lower()[0] for c in text)   # 一个字一个字转小写，长度不变，和每个字的把握对得上
    hit = _judged('douyin', _hits(low, confs, cfg.min_score, cfg.douyin_words, (),
                                  _ignore_words(cfg, True) + DOUYIN_MENTIONS), low, cfg)
    if hit:
        return hit
    # 「?音号：dy123」「@用户名」这种写法本身就是账号，不用再判断词义
    return _first(text, confs, cfg.min_score, (), DOUYIN_PATTERNS + ([AT_PATTERN] if cfg.check_at else []),
                  _ignore_words(cfg))


def find_price(text, cfg, confs=None):
    return _judged('price', _hits(text, confs, cfg.min_score, cfg.price_words, PRICE_PATTERNS, _ignore_words(cfg)),
                   text, cfg)


# ---------------------------------------------------------------- AI 判断词义
AI_KEY_NAME = 'AI密钥.dat'
AI_NOT = 'AI 判断不算：'   # 保留的视频里，被 AI 判断不是那个意思的词（筛选记录的「原因」）   # 软件里填的密钥，用 Windows 自带的加密（DPAPI，只有这台电脑的这个用户解得开）存着
_MEANING = {
    'price': ('在说价格或花多少钱（报价、优惠、到手价、问多少钱、和别的东西比价都算）',
              '这个词在这里是别的意思（比如「秒杀全场」「独特价值」「实现价值」），或者只是夸张、感叹，并没有在说价格'),
    'douyin': ('抖音账号、抖音号、抖音水印，或者让人去抖音搜索、关注',
               '只是提到抖音这个平台（比如「抖音同款」「在抖音很火」），或者这个词在这里是别的意思'),
}
_JUDGE_SYSTEM = ('你是短视频素材审核助手。用户给出视频画面上的字或口播里的一段原话，以及其中被关键词规则命中的词。'
                 '请看整句话的意思，判断这个词在这里是不是：{yes}。\n'
                 '回答「否」的情况：{no}。\n'
                 '画面上的字可能有识别错的字、几行连在一起。只回答一个字：是 或 否。')


def _dpapi(data, protect):
    """Windows DPAPI（当前用户）加密 / 解密，和窗口程序里存密钥用的是同一个"""
    import ctypes
    from ctypes import wintypes

    class Blob(ctypes.Structure):
        _fields_ = [('cbData', wintypes.DWORD), ('pbData', ctypes.POINTER(ctypes.c_char))]

    buf = ctypes.create_string_buffer(data, len(data))
    inp = Blob(len(data), ctypes.cast(buf, ctypes.POINTER(ctypes.c_char)))
    out = Blob()
    crypt32 = ctypes.windll.crypt32
    fn = crypt32.CryptProtectData if protect else crypt32.CryptUnprotectData
    if not fn(ctypes.byref(inp), None, None, None, None, 0x1, ctypes.byref(out)):   # 0x1 = 不弹任何界面
        raise OSError('密钥解不开（是不是换了电脑或者换了 Windows 用户？在「筛选规则」里重新填一次）')
    try:
        return ctypes.string_at(out.pbData, out.cbData)
    finally:
        ctypes.windll.kernel32.LocalFree(out.pbData)


def load_ai_key():
    """筛选规则里存的密钥；没填返回空字符串。测试时可以用环境变量 SUCAI_AI_KEY 直接给"""
    if os.environ.get('SUCAI_AI_KEY'):
        return os.environ['SUCAI_AI_KEY'].strip()
    path = os.path.join(DATA_DIR, AI_KEY_NAME)
    if not os.path.exists(path):
        return ''
    with open(path, 'rb') as f:
        return _dpapi(f.read(), False).decode('utf-8').strip()


class SenseJudge:
    """关键词命中以后，把整句话交给 AI（DeepSeek 或者别的 OpenAI 兼容接口）看这个词在这里是不是那个意思。
    同一句话同一个词只问一次；连不上、出错、回答看不懂，都按原来的规则算命中（宁可多筛，不漏掉）。
    连着出错 3 次，这次筛选就不再问了"""
    FAIL_LIMIT = 3

    def __init__(self, url, model, key, log, timeout=15.0):
        self.url = (url or 'https://api.deepseek.com').strip().rstrip('/')
        if not self.url.endswith('/chat/completions'):
            self.url += '/chat/completions'
        self.model = (model or 'deepseek-flash').strip()
        self.key = key
        self.log = log
        self.timeout = timeout
        self.cache = {}
        self.lock = threading.Lock()
        self.fails = 0
        self.off = False
        self.asked = 0
        self.overturned = []   # 这个视频里 AI 判断不算的 (词, 原话)

    def start_video(self):
        with self.lock:
            self.overturned = []

    def counts(self, kind, hit, text, a, b):
        if kind == 'price' and hit.startswith('¥'):
            return True   # ¥19.9 不会是别的意思
        ctx = text[max(0, a - 40):b + 40].strip()
        key = (kind, hit, ctx)
        with self.lock:   # 一次只问一个：真正要问的很少，也免得几份文字识别同时问同一句
            if self.off:
                return True
            if key not in self.cache:
                self.cache[key] = self._ask(kind, hit, ctx)
            ok = self.cache[key]
            if not ok and (hit, ctx) not in self.overturned:
                self.overturned.append((hit, ctx))
                self.log('　　AI 判断「%s」在这里不是%s，不算：%s' % (hit, '价格' if kind == 'price' else '抖音号', ctx[:40]))
            return ok

    def _ask(self, kind, hit, ctx):
        yes, no = _MEANING[kind]
        body = json.dumps({
            'model': self.model,
            'messages': [{'role': 'system', 'content': _JUDGE_SYSTEM.format(yes=yes, no=no)},
                         {'role': 'user', 'content': '命中的词：「%s」\n原话：%s' % (hit, ctx)}],
            'temperature': 0,
            'max_tokens': 16,
            'stream': False,
        }, ensure_ascii=False).encode('utf-8')
        try:
            answer = self._post(body)
        except Exception as e:
            self.fails += 1
            why = _http_why(e)
            if self.fails >= self.FAIL_LIMIT:
                self.off = True
                self.log('AI 判断词义连着 %d 次没成功（%s），这次先按关键词规则算。' % (self.fails, why))
            return True
        self.fails = 0
        self.asked += 1
        a = answer.strip().strip('。.「」"\' \n')
        if a.startswith('否') or a.lower().startswith('no'):
            return False
        return True

    def _post(self, body):
        import urllib.request
        req = urllib.request.Request(self.url, data=body, method='POST', headers={
            'Content-Type': 'application/json', 'Authorization': 'Bearer ' + self.key})
        # 先按系统代理走；代理那头没开（本机代理软件关了）就直连再试一次
        last = None
        for handlers in ((), (urllib.request.ProxyHandler({}),)):
            try:
                with urllib.request.build_opener(*handlers).open(req, timeout=self.timeout) as r:
                    data = json.loads(r.read().decode('utf-8'))
                return data['choices'][0]['message']['content'] or ''
            except urllib.error.HTTPError:
                raise   # 服务器回了话（密钥不对、余额不足……），换直连也一样
            except Exception as e:
                last = e
        raise last


def _http_why(e):
    """出错原因写成人看得懂的话"""
    import urllib.error
    if isinstance(e, urllib.error.HTTPError):
        return {401: '密钥不对', 402: '账户余额不足', 403: '没有权限', 404: '接口地址或模型名不对',
                429: '请求太频繁'}.get(e.code, '服务器返回 %d' % e.code)
    if isinstance(e, (TimeoutError,)) or 'timed out' in str(e):
        return '连接超时'
    return '连不上：%s' % str(e)[:60]


def make_judge(cfg, log):
    """按设置建词义判断；没开、没填密钥、密钥解不开，都返回 None（照原来的规则筛）"""
    if not cfg.ai_on:
        return None
    try:
        key = load_ai_key()
    except Exception as e:
        log('AI 判断词义没用上：%s' % e)
        return None
    if not key:
        log('AI 判断词义开着，但还没填密钥（在「筛选规则」里填），这次按关键词规则算。')
        return None
    return SenseJudge(cfg.ai_url, cfg.ai_model, key, log)


def join_lines(lines):
    """一帧里认出的几行字连成一串（行和行之间空一格），同时带上每个字的把握；
    规整写法（norm）以后也一个字对一个把握。lines 是 [(文字, 整行把握, 每个字的把握或 None)]"""
    chars, confs = [], []
    for txt, score, cs in lines:
        if chars:
            chars.append(' ')
            confs.append(None)
        if cs is None or len(cs) != len(txt):
            cs = [score] * len(txt)
        for ch, c in zip(txt, cs):
            for x in norm(ch):
                chars.append(x)
                confs.append(float(c))
    return ''.join(chars), confs


def fmt_t(sec):
    sec = int(sec or 0)
    return '%d:%02d' % (sec // 60, sec % 60)


# ---------------------------------------------------------------- 识别引擎
def cpu_plan(frame_on=True):
    """怎么分 CPU：(文字识别开几份, 每份几个线程, 语音识别几个线程)
    识别组件默认把所有核都用上，在现在常见的大小核 CPU 上线程之间互相等，反而慢一倍多。
    实测每份 4 个线程最快；核多的电脑就多开几份，同时认不同的帧。
    5~8 线程的电脑开两份、每份少几个线程更快（实测快一成半）；这时画面和语音一起查，
    语音少分两个线程（它比画面快得多，不拖后腿），只查语音时还是给足线程。"""
    n = os.cpu_count() or 4
    if n <= 4:
        workers, threads, asr = 1, 2, 2
    elif n <= 8:
        workers, threads = 2, (3 if n >= 8 else 2)
        asr = 2 if frame_on else 4
    else:
        workers, threads, asr = (2 if n <= 12 else 3), 4, 4
    env = os.environ.get  # 开发时用来对比不同分法
    return (int(env('SUCAI_OCR_WORKERS') or workers), int(env('SUCAI_OCR_THREADS') or threads),
            int(env('SUCAI_ASR_THREADS') or asr))


def _ort_tune():
    """文字识别组件的两处设置，认出来的字和把握一模一样，只是更快：
    1. 线程干完一步默认原地空转等下一步。几份文字识别和语音识别一起跑时，空转的线程白白占着 CPU，
       干活的线程反而慢。改成闲下来就休息（v2.2）。
    2. 认字那一步的内存池（v2.3）。识别组件默认关着它：每认一批字都向系统要一大块新内存、用完就还，
       系统每次都要把新给的内存清零，一帧要清一个多 G，在内存带宽有限的笔记本上比认字本身还费时间。
       打开以后同一块内存反复用，认字快四成；每份文字识别多占 70MB 左右。
       找字那一步实测打开不见快、反而每份多占 500MB，所以不开。"""
    spin = os.environ.get('SUCAI_OCR_SPIN') != '1'    # 开发时对比用
    arena = os.environ.get('SUCAI_REC_ARENA') != '0'
    if not (spin or arena):
        return False
    try:
        from rapidocr_onnxruntime.utils import infer_engine
        cls = infer_engine.OrtInferSession
        orig = cls._init_sess_opts
    except Exception:
        return False
    if getattr(orig, 'tuned', False):
        return True

    def init_sess_opts(config):
        so = orig(config)
        if spin:
            try:
                so.add_session_config_entry('session.intra_op.allow_spinning', '0')
            except Exception:
                pass
        try:
            model = os.path.basename(str(config.get('model_path') or '')).lower()
            if arena and '_rec' in model:
                so.enable_cpu_mem_arena = True
        except Exception:
            pass
        return so
    init_sess_opts.tuned = True
    cls._init_sess_opts = staticmethod(init_sess_opts)
    return True


def _char_confs(rapid):
    """让文字识别把每个字各自的把握也带回来（v2.3）。原来只给一整行的平均把握：一行里有几个字认得含糊，
    整行就不算数，里面清清楚楚的「抖音号」也跟着丢了；反过来一行大体清楚，含糊认出来的「1元」也会算数。
    现在只看命中的那几个字认得有没有把握。先拿随机数据和原来的算法核对，有一点不一样就不改"""
    try:
        import numpy as np
        dec = rapid.text_rec.postprocess_op
        orig = dec.decode
        chars = dec.character
        ignored = list(dec.get_ignored_tokens())
        if not all(len(c) == 1 for c in chars[1:]):
            return False

        def decode(text_index, text_prob=None, return_word_box=False, is_remove_duplicate=False):
            if return_word_box or text_prob is None:
                return orig(text_index, text_prob, return_word_box, is_remove_duplicate)
            out = []
            for b in range(len(text_index)):
                idx = text_index[b]
                sel = np.ones(len(idx), dtype=bool)
                if is_remove_duplicate:
                    sel[1:] = idx[1:] != idx[:-1]
                for tok in ignored:
                    sel &= idx != tok
                conf = np.array(text_prob[b][sel]).tolist()
                text = ''.join(chars[i] for i in idx[sel])
                out.append((text, np.mean(conf or [0]).tolist(), conf))
            return out

        rng = np.random.default_rng(5)
        preds = rng.random((4, 40, len(chars))).astype(np.float32)
        preds[:, ::3, 0] += 1.0   # 留一些空白，像真的一样
        ti, tp = preds.argmax(axis=2), preds.max(axis=2)
        want, got = orig(ti, tp, False, True), decode(ti, tp, False, True)
        if [tuple(w) for w in want] != [g[:2] for g in got] or any(len(g[0]) != len(g[2]) for g in got):
            return False
    except Exception:
        return False
    dec.decode = decode
    return True


class _BucketRec:
    """认字时按字块的长短分批（v2.3）。识别组件原来 6 块字一批来认，一批里每块都要补白补到最长那块的宽度：
    短短的「包邮」「抖音」被补成一整行宽再认，白算不少，把握还被拉低（实测 0.77 → 1.00）。
    现在长短差不多（最多差三成）的才放一批。认出来的字和原来一样，短字块的把握更准，认字快两成。"""
    STEP = 1.3

    def __init__(self, rec):
        self.rec = rec
        shape = getattr(rec, 'rec_image_shape', None) or [3, 48, 320]
        self.base = float(shape[2]) / float(shape[1])
        self.batch = max(1, int(getattr(rec, 'rec_batch_num', 6) or 6))

    def __getattr__(self, name):
        return getattr(self.rec, name)

    def __call__(self, crops, *args, **kw):
        if any(args) or any(kw.values()) or not isinstance(crops, list) or len(crops) < 2:
            return self.rec(crops, *args, **kw)
        ratio = [max(self.base, c.shape[1] / float(max(1, c.shape[0]))) for c in crops]
        order = sorted(range(len(crops)), key=ratio.__getitem__)
        out, spent, i = [None] * len(crops), 0.0, 0
        while i < len(order):
            j = i + 1
            while j < len(order) and j - i < self.batch and ratio[order[j]] <= ratio[order[i]] * self.STEP:
                j += 1
            group = order[i:j]
            res, el = self.rec([crops[k] for k in group])
            for k, r in zip(group, res):
                out[k] = r
            spent += el or 0.0
            i = j
        return out, spent


class _LutPreProcess:
    """文字检测前的像素换算（÷255、减 0.5、再 ÷0.5）。原来每帧要做好几遍整幅图的浮点运算，
    这里把 256 种像素值事先算好放进表里，查一次表就完成。表是用原来的算法算的，结果一模一样。"""

    def __init__(self, pre, lut):
        self.pre = pre
        self.lut = lut

    def __call__(self, img):
        if getattr(img, 'dtype', None) != 'uint8' or img.ndim != 3 or img.shape[2] != 3:
            return self.pre(img)
        import cv2
        import numpy as np
        img = self.pre.resize(img)
        if img is None:
            return None
        return np.ascontiguousarray(cv2.LUT(img, self.lut).transpose(2, 0, 1))[None]


def _lut_det_pre(rapid):
    """给一份文字识别换上查表的像素换算。先拿一张图核对，和原来的结果有一点不同就不换"""
    try:
        import numpy as np
        det = rapid.text_det
        orig_get = det.get_preprocess
        pre = orig_get(1280)
        probe = np.repeat(np.arange(256, dtype=np.uint8).reshape(1, 256, 1), 3, axis=2)
        lut = np.ascontiguousarray(pre.normalize(probe).astype(np.float32))
        test = np.random.default_rng(7).integers(0, 256, size=(72, 120, 3), dtype=np.uint8)
        want, got = pre(test), _LutPreProcess(pre, lut)(test)
        if want is None or got is None or want.shape != got.shape or not np.array_equal(want, got):
            return False
    except Exception:
        return False

    def get_preprocess(max_wh):
        return _LutPreProcess(orig_get(max_wh), lut)
    det.get_preprocess = get_preprocess
    return True


class TextReuse:
    """一个视频里认过的字块（每个视频一份，几份文字识别共用）。
    新的一帧里检测到的字块，如果前几秒在同一个位置认过，而且这一块连同四周一圈的画面几乎没变
    （标题、贴纸、水印、还没换的字幕），就直接用上次认出来的字，不再认一遍。
    位置挪了、旁边多出字、画面有一点变化（越淡的字要求越严），都照常认；同一块字最多沿用 4 秒，
    到时候重新认一遍。"""
    MAX_AGE = 4.0   # 秒，和「画面几乎一样的帧 4 秒内跳过」一致
    PAD = 0.3       # 比对时字块四周多带上的一圈，按字高算
    SIG_H = 24      # 比对用的缩小图高度

    def __init__(self):
        self.lock = threading.Lock()
        self.items = []   # (秒, 画面尺寸, 字块范围, 比对范围, 缩小图, 门槛, 认出来的结果)
        self.reused = 0
        self.fresh = 0

    @staticmethod
    def _rect(box):
        xs = [float(p[0]) for p in box]
        ys = [float(p[1]) for p in box]
        return min(xs), min(ys), max(xs), max(ys)

    @staticmethod
    def _near(a, b):
        tol = max(2.0, 0.25 * (a[3] - a[1]))
        return all(abs(a[k] - b[k]) <= tol for k in range(4))

    def _region(self, r, shape):
        p = self.PAD * max(1.0, r[3] - r[1])
        return (max(0, int(r[0] - p)), max(0, int(r[1] - p)),
                min(shape[1], int(math.ceil(r[2] + p))), min(shape[0], int(math.ceil(r[3] + p))))

    def _sig(self, img, reg):
        import cv2
        g = cv2.cvtColor(img[reg[1]:reg[3], reg[0]:reg[2]], cv2.COLOR_BGR2GRAY)
        w = max(1, int(round(g.shape[1] * self.SIG_H / float(g.shape[0]))))
        return cv2.resize(g, (w, self.SIG_H), interpolation=cv2.INTER_AREA).astype('int16')

    def _worst(self, a, b):
        """两张缩小图按半个字宽分块比，返回差得最多的那一块的平均差（0~255）"""
        cols = abs(a - b).mean(axis=0)
        step = self.SIG_H // 2
        return max(float(cols[k:k + step].mean()) for k in range(0, len(cols), step))

    def lookup(self, img, t, boxes):
        """返回 (每个字块沿用的结果，没有的是 None, 要重新认的字块序号)"""
        with self.lock:
            items = [e for e in self.items if abs(t - e[0]) <= self.MAX_AGE and e[1] == img.shape]
        out, todo = [None] * len(boxes), []
        for i, box in enumerate(boxes):
            r = self._rect(box)
            best = None
            for e in items:
                if not self._near(r, e[2]):
                    continue
                cur = self._sig(img, e[3])
                if cur.shape != e[4].shape:
                    continue
                worst = self._worst(cur, e[4])
                if worst <= e[5] and (best is None or worst < best[0]):
                    best = (worst, e[6])
            if best is None:
                todo.append(i)
            else:
                out[i] = best[1]
        with self.lock:
            self.reused += len(boxes) - len(todo)
        return out, todo

    def store(self, img, t, boxes, results):
        new = []
        for box, res in zip(boxes, results):
            r = self._rect(box)
            reg = self._region(r, img.shape)
            if reg[2] - reg[0] < 2 or reg[3] - reg[1] < 2:
                continue
            sig = self._sig(img, reg)
            # 字越淡，画面差一点就可能是换了字，要求越严
            limit = min(8.0, max(2.5, 0.15 * float(sig.std())))
            new.append((t, img.shape, r, reg, sig, limit, res))
        with self.lock:
            self.fresh += len(boxes)
            keep = [e for e in self.items if abs(t - e[0]) <= self.MAX_AGE + 2]
            for n in new:  # 同一个位置只留最新认的那次
                keep = [e for e in keep if not (e[0] <= n[0] and self._near(n[2], e[2]))]
            self.items = keep + new


class _ReuseHook:
    """接在一份文字识别里：检测完字块、认字之前，先看看哪些字块能沿用 TextReuse 里认过的结果"""

    def __init__(self, rapid):
        self.det, self.rec = rapid.auto_text_det, rapid.text_rec
        self.job = None   # (TextReuse, 秒)；None = 这次照常认
        self.img = self.boxes = None
        rapid.auto_text_det = self._det
        rapid.text_rec = self._rec

    @classmethod
    def attach(cls, rapid):
        if not (callable(getattr(rapid, 'auto_text_det', None)) and callable(getattr(rapid, 'text_rec', None))):
            return None
        return cls(rapid)

    def _det(self, img):
        boxes, el = self.det(img)
        self.img, self.boxes = (img, boxes) if self.job is not None else (None, None)
        return boxes, el

    def _rec(self, crops, *args, **kw):
        job, img, boxes = self.job, self.img, self.boxes
        self.img = self.boxes = None
        if (job is None or img is None or boxes is None or any(args) or any(kw.values())
                or not isinstance(crops, list) or len(crops) != len(boxes)):
            return self.rec(crops, *args, **kw)
        reuse, t = job
        try:
            out, todo = reuse.lookup(img, t, boxes)
        except Exception:
            return self.rec(crops, *args, **kw)
        if not todo:
            return out, 0.0
        res, el = self.rec([crops[i] for i in todo], *args, **kw)
        for i, r in zip(todo, res):
            out[i] = r
        try:
            reuse.store(img, t, [boxes[i] for i in todo], res)
        except Exception:
            pass
        return out, el


LINE_FLOOR = 0.5   # 整行平均把握低于这个的不看（识别组件原来自己就按 0.5 筛）


class OcrEngine:
    def __init__(self, threads=4):
        import onnxruntime  # noqa: F401  必须比 cv2 先加载，否则在部分电脑上会直接崩溃
        _ort_tune()
        try:
            from rapidocr_onnxruntime import RapidOCR
        except ImportError:
            from rapidocr import RapidOCR
        try:
            self.engine = RapidOCR(intra_op_num_threads=threads)
        except TypeError:
            self.engine = RapidOCR()
        _lut_det_pre(self.engine)
        self.char_confs = os.environ.get('SUCAI_LINE_SCORE') != '1' and _char_confs(self.engine)
        if os.environ.get('SUCAI_NO_BUCKET') != '1' and callable(getattr(self.engine, 'text_rec', None)):
            self.engine.text_rec = _BucketRec(self.engine.text_rec)
        if self.char_confs and hasattr(self.engine, 'text_score'):
            self.engine.text_score = 0.0   # 整行的门槛在下面自己判断
        try:
            self.hook = _ReuseHook.attach(self.engine)
        except Exception:
            self.hook = None
        # 视频里的字基本都是正着的，不用先判断文字方向，每帧能省不少时间
        self.kw = {'use_cls': False}

    def __call__(self, img, min_score, reuse=None, t=0.0):
        """reuse：这个视频的 TextReuse（没有就每块字都重新认）；t：这一帧在第几秒。
        返回 [(文字, 整行把握, 每个字的把握或 None)]。带了每个字的把握时，整行把握够 0.5 就留下，
        够不够「可信度」由命中的那几个字决定（_sure）；没带的还是按整行把握筛"""
        hook = self.hook
        if hook is not None:
            hook.job = (reuse, t) if reuse is not None else None
        try:
            try:
                out = self.engine(img, **self.kw)
            except TypeError:  # 老版本不认这个参数
                self.kw = {}
                out = self.engine(img)
        finally:
            if hook is not None:
                hook.job = None
        res = out[0] if isinstance(out, tuple) else out
        if res is None:
            return []
        floor = min(LINE_FLOOR, min_score) if self.char_confs else min_score
        if hasattr(res, 'txts'):  # 新版返回对象
            txts = list(res.txts or [])
            scores = list(res.scores or [1.0] * len(txts))
            return [(str(x), float(s), None) for x, s in zip(txts, scores) if float(s) >= min_score]
        lines = []
        for item in res:  # 旧版返回 [框, 文字, 分数(, 每个字的把握)]
            try:
                s = float(item[2])
                if s >= floor:
                    cs = item[3] if self.char_confs and len(item) > 3 and isinstance(item[3], list) else None
                    lines.append((str(item[1]), s, cs))
            except (IndexError, TypeError, ValueError):
                continue
        return lines


class OcrPool:
    """几份文字识别，同时认不同的帧"""

    def __init__(self, workers, threads):
        self.engines = [OcrEngine(threads) for _ in range(max(1, workers))]


MODEL_FILES = ['config.json', 'model.bin', 'tokenizer.json', 'vocabulary.*', 'preprocessor_config.json']


def ensure_model(size, log):
    """语音模型在本地就直接用，不在就下载。返回模型文件夹"""
    if os.path.isdir(size):  # 设置里直接写了模型文件夹
        return size
    d = os.path.join(MODEL_DIR, 'faster-whisper-' + size)
    if os.path.exists(os.path.join(d, 'model.bin')) and os.path.exists(os.path.join(d, 'config.json')):
        return d
    from huggingface_hub import snapshot_download
    last = None
    for ep in ('https://hf-mirror.com', 'https://huggingface.co'):
        try:
            log('软件里没带语音模型 %s，正在联网下载（%s），要几分钟……' % (size, ep.split('//')[1]))
            snapshot_download('Systran/faster-whisper-' + size, local_dir=d, endpoint=ep,
                              allow_patterns=MODEL_FILES)
            if os.path.exists(os.path.join(d, 'model.bin')):
                log('语音模型下载好了。')
                return d
        except Exception as e:
            last = e
            log('　　这个地址下载失败：%s' % str(e)[:150])
    raise RuntimeError('语音模型 %s 下载不下来。点软件里的「模型下载」下载，或者在「筛选规则」里把模型改回 small（%s）'
                       % (size, str(last)[:200]))


ASR_PROMPT = '以下是普通话的句子。'


class AsrEngine:
    def __init__(self, size, log=print, threads=4):
        import onnxruntime  # noqa: F401  同上
        path = ensure_model(size, log)
        from faster_whisper import WhisperModel
        self.model = WhisperModel(path, device='cpu', compute_type='int8', cpu_threads=max(1, threads))
        self.every_window = os.environ.get('SUCAI_ASR_FIRST_PROMPT') != '1'

    def transcribe(self, path):
        # temperature 只给 0：听不清的段落不再换参数重听好几遍，省时间。
        # 「以下是普通话的句子」让它写简体字。语音识别每 30 秒听一段，原来这句提示只给第一段，
        # 后面的段落常常写成繁体（「價錢」「長度」），现在每一段都给（v2.3）；第一段和原来完全一样
        kw = dict(language='zh', vad_filter=True, beam_size=1, best_of=1, temperature=0.0,
                  condition_on_previous_text=False)
        if self.every_window:
            try:
                return self.model.transcribe(path, hotwords=ASR_PROMPT, **kw)
            except TypeError:   # 老版本没有这个参数
                self.every_window = False
        return self.model.transcribe(path, initial_prompt=ASR_PROMPT, **kw)


# ---------------------------------------------------------------- 检查一个视频
class Progress:
    """把「看到第几秒了」换算成百分比报给窗口，最多半秒报一次"""

    def __init__(self, report):
        self.report = report
        self.last = 0.0

    def __call__(self, stage, pct, force=False):
        now = time.time()
        if not force and now - self.last < 0.5:
            return
        self.last = now
        if self.report:
            self.report(stage, max(0, min(100, int(pct))))


class StageProgress:
    """画面和语音同时查：进度条跟着画面走（一般画面慢），画面看完了还在听语音，就显示语音"""

    def __init__(self, prog, frames_on):
        self.prog = prog
        self.frames_done = not frames_on

    def frames(self, stage, pct, force=False):
        if pct >= 100:
            self.frames_done = True
        self.prog('画面', pct, force)

    def audio(self, stage, pct, force=False):
        if self.frames_done:
            self.prog('语音', pct, force)


class Halt:
    """该停下了：用户点了停止，或者「找到就停」时另一边已经找到问题，或者画面那边出错了"""

    def __init__(self, stop):
        self.stop = stop
        self.found = threading.Event()
        self.abort = threading.Event()

    def is_set(self):
        return self.stop.is_set() or self.found.is_set() or self.abort.is_set()


def video_duration(box, vs):
    try:
        if box.duration:
            return float(box.duration) / 1000000.0
        if vs.duration and vs.time_base:
            return float(vs.duration * vs.time_base)
    except Exception:
        pass
    return 0.0


def frame_turns(frame):
    """画面要逆时针转几个 90 度才是正的。手机竖着拍的视频，画面常常是横着存的，另外记一个「播放时转 90 度」：
    不转过来，字是躺着的，文字识别认不出来（v2.3.1）"""
    try:
        return int(round(float(getattr(frame, 'rotation', 0) or 0) / 90.0)) % 4
    except (TypeError, ValueError, OverflowError):
        return 0


def iter_frames(path, interval):
    """每隔 interval 秒取一帧，返回 (秒, 总时长, 画面, 缩略图)。画面已经按视频里记的方向转正"""
    import av
    import numpy as np
    with av.open(path) as box:
        vs = next((s for s in box.streams if s.type == 'video'), None)
        if vs is None:
            return
        vs.thread_type = 'AUTO'
        if os.environ.get('SUCAI_DECODE_ALL') != '1':
            # 只解码会被别的帧参考的那些帧，一秒取一帧完全够用，解码快不少
            vs.codec_context.skip_frame = 'NONREF'
        total = video_duration(box, vs)
        next_t = 0.0
        for frame in box.decode(vs):
            t = frame.time
            if t is None and frame.pts is not None:
                t = float(frame.pts * vs.time_base)
            if t is None or t + 1e-6 < next_t:
                continue
            next_t = t + interval
            w, h = frame.width, frame.height
            k = min(1.0, 1280.0 / max(w, h))
            img = frame.reformat(width=max(2, int(w * k) // 2 * 2), height=max(2, int(h * k) // 2 * 2),
                                 format='bgr24').to_ndarray()
            turns = frame_turns(frame)
            if turns:
                img = np.ascontiguousarray(np.rot90(img, turns))
            thumb = frame.reformat(width=96, height=96, format='gray').to_ndarray()
            yield t, total, img, thumb


def check_frames(path, cfg, pool, halt, prog):
    """几份文字识别同时认不同的帧。返回 {原因: (命中内容, 秒)}"""
    found = {}  # 原因 -> (命中内容, 秒)
    lock = threading.Lock()
    done = threading.Event()  # 画面这边已经不用再看了
    errors = []
    jobs = queue.Queue(maxsize=len(pool.engines) * 2)
    reuse = None if os.environ.get('SUCAI_NO_REUSE') == '1' else TextReuse()

    def work(ocr):
        while True:
            job = jobs.get()
            if job is None:
                return
            if halt.is_set() or done.is_set():
                continue
            t, img = job
            # 这一帧不管哪里出错都只记下来：这个线程要是退出了，没人取帧，看画面那边会一直等下去
            try:
                lines = ocr(img, cfg.min_score, reuse, t)
                if not lines:
                    continue
                text, confs = join_lines(lines)
                # 先找命中（可能要问 AI，不能占着锁），再记下来
                hits = [(reason, finder(text, cfg, confs))
                        for reason, finder in (('画面有抖音号', find_douyin), ('画面写了价格', find_price))]
                with lock:
                    for reason, hit in hits:
                        if hit and (reason not in found or t < found[reason][1]):
                            found[reason] = (hit, t)
                    if found and (cfg.stop_early or len(found) == 2):
                        done.set()
                        if cfg.stop_early:
                            halt.found.set()
            except Exception as e:
                errors.append(e)

    workers = [threading.Thread(target=work, args=(o,), daemon=True) for o in pool.engines]
    for w in workers:
        w.start()
    frames = iter_frames(path, cfg.interval)
    prev, last_ocr = None, -999.0
    broken = None
    try:
        for t, total, img, thumb in frames:
            if halt.is_set() or done.is_set():
                break
            if total:
                prog('画面', t * 100.0 / total)
            # 和上一帧几乎一样，且 4 秒内看过，就跳过省时间
            cur = thumb.astype('int16')
            if prev is not None and t - last_ocr < 4 and abs(cur - prev).mean() < 0.8:
                continue
            prev, last_ocr = cur, t
            jobs.put((t, img))
    except Exception as e:
        broken = e   # 视频读到一半坏了（没下完整之类）：前面已经看到的问题照样算数
    finally:
        frames.close()
        for _ in workers:
            jobs.put(None)
        for w in workers:
            w.join()
    if broken is not None and not found:
        raise broken
    if errors and not found:
        raise errors[0]
    prog('画面', 100, True)
    return found


def check_audio(path, cfg, asr, halt, prog):
    found = {}
    segs, info = asr.transcribe(path)
    total = float(getattr(info, 'duration', 0) or 0)
    prog('语音', 0, True)
    for seg in segs:
        if halt.is_set():
            break
        if total:
            prog('语音', seg.end * 100.0 / total)
        raw = (seg.text or '').strip()
        text = norm_speech(raw)
        if '语音说了价格' not in found:
            hit = find_price(text, cfg)
            if hit:
                found['语音说了价格'] = ('%s（原话：%s）' % (hit, raw[:40]), seg.start)
        if cfg.audio_douyin and '语音提到抖音' not in found:
            hit = find_douyin(text, cfg)
            if hit:
                found['语音提到抖音'] = ('%s（原话：%s）' % (hit, raw[:40]), seg.start)
        if found and cfg.stop_early:
            halt.found.set()
            break
    prog('语音', 100, True)
    return found


def check_video(path, cfg, pool, asr, stop, log, prog):
    """返回 {原因: (命中内容, 秒)}；空字典=没问题；None=被停止。
    看画面和听语音同时进行，「找到就停」时一边找到问题，另一边也马上停下"""
    halt = Halt(stop)
    stages = StageProgress(prog, pool is not None)
    audio, audio_err = {}, []

    def run_audio():
        try:
            audio.update(check_audio(path, cfg, asr, halt, stages.audio))
        except Exception as e:  # 没有声音轨道之类
            audio_err.append(e)

    th = None
    if asr is not None:
        th = threading.Thread(target=run_audio, daemon=True)
        th.start()
    try:
        frames = check_frames(path, cfg, pool, halt, stages.frames) if pool is not None else {}
    except Exception:
        halt.abort.set()  # 画面读不了，这个视频反正要记成出错，语音不用再听完
        raise
    finally:
        if th is not None:
            th.join()
    if stop.is_set():
        return None
    if audio_err:
        log('　　语音没法识别，跳过语音检查：%s' % str(audio_err[0])[:60])
    found = dict(frames)
    found.update(audio)
    return found


# ---------------------------------------------------------------- 文件夹处理
def _files(folder, recursive):
    """文件夹里的文件 (相对路径, DirEntry)，recursive 时连子文件夹（「已筛掉」和 . 开头的不看）。
    文件夹本身打不开时报错（OSError），里面哪个子文件夹打不开就跳过它"""
    pending = ['']
    while pending:
        sub = pending.pop()
        try:
            it = os.scandir(os.path.join(folder, sub) if sub else folder)
        except OSError:
            if not sub:
                raise
            continue
        with it:
            for e in it:
                rel = os.path.join(sub, e.name) if sub else e.name
                try:
                    if e.is_dir():
                        if recursive and e.name != REJECT_DIR and not e.name.startswith('.') and not e.is_symlink():
                            pending.append(rel)
                    elif e.is_file():
                        yield rel, e
                except OSError:
                    continue


def scan_videos(folder, recursive):
    """文件夹里的视频 -> (大小, 修改时间)。大小和时间是列文件夹时顺带拿到的，只用来看「变没变」"""
    out = {}
    for rel, e in _files(folder, recursive):
        if e.name.lower().endswith(VIDEO_EXT):
            try:
                st = e.stat()
            except OSError:
                continue
            out[rel] = (st.st_size, st.st_mtime_ns)
    return out


def is_stable(path):
    """文件已经写完：不是空的，而且最近几秒没再变（刚下好的多等一下）"""
    try:
        st = os.stat(path)
        if st.st_size <= 0:
            return False
        if time.time() - st.st_mtime > 5:
            return True
        time.sleep(1.5)
        return st.st_size == os.path.getsize(path)
    except OSError:
        return False


def read_text(path):
    """读文字文件：UTF-8（可能带 BOM），或者被 Excel、记事本另存成的 ANSI（GBK）。
    一行一行判断，所以 Excel 存成 GBK 以后旧版本又接着写进 UTF-8 的记录，也都能读对"""
    with open(path, 'rb') as f:
        data = f.read()
    try:
        text = data.decode('utf-8')
    except UnicodeDecodeError:
        parts = []
        for line in data.splitlines(True):  # 换行符不会出现在 GBK 汉字的字节里，按行切开是安全的
            try:
                parts.append(line.decode('utf-8'))
            except UnicodeDecodeError:
                parts.append(line.decode('gbk', errors='replace'))
        text = ''.join(parts)
    return text[1:] if text.startswith('﻿') else text


def file_encoding(path):
    """接着往文件里写用的编码：被 Excel 另存成 ANSI（GBK）的接着用 GBK，Excel 里看着才不乱码；其他用 UTF-8"""
    try:
        with open(path, 'rb') as f:
            f.read().decode('utf-8')
    except UnicodeDecodeError:
        return 'gbk'
    except OSError:
        pass
    return 'utf-8'


_FORMULA = ('=', '+', '-', '@')
_PADS = (chr(0x200b), chr(0x3000))   # 零宽空格（UTF-8 的记录）/ 全角空格（被 Excel 存成 GBK 的记录，GBK 里没有零宽空格）


def safe_cell(s, pad):
    """Excel 打开 CSV 时，把 = + - @ 开头的格子当成公式：「@用户名」显示成 #NAME?，存一下就真变了。
    前面加一个看不见的字符，Excel 就当成普通文字。读的时候去掉（plain_cell，窗口里的 Report 也一样）"""
    s = '' if s is None else str(s)
    return pad + s if s[:1] in _FORMULA else s


def plain_cell(s):
    s = s or ''
    return s[1:] if s[:1] in _PADS and s[1:2] in _FORMULA else s


def _when(s):
    """筛选记录、筛选记忆里的时间（被 Excel 另存过的也认：2026/11/7 21:30）；认不出来是 None"""
    s = (s or '').strip()
    for f in ('%Y-%m-%d %H:%M:%S', '%Y/%m/%d %H:%M:%S', '%Y-%m-%d %H:%M', '%Y/%m/%d %H:%M'):
        try:
            return datetime.strptime(s, f)
        except ValueError:
            continue
    return None


def load_done(folder):
    """记录里有的视频都算查过了；最后一条是「重查」（在软件里点了重新检查）的除外。
    返回 {相对路径: (结果, 检查时间)}，都是这个视频最近的一条"""
    done = {}
    p = os.path.join(folder, REPORT_NAME)
    if not os.path.exists(p):
        return done
    try:
        for row in csv.DictReader(io.StringIO(read_text(p), newline='')):
            res, rel = row.get('结果'), plain_cell(row.get('文件'))
            if res in ('保留', '筛掉', '出错', '放回'):
                done[rel] = (res, row.get('检查时间') or '')
            elif res == '重查':
                done.pop(rel, None)
    except Exception:
        pass
    return done


def write_report(folder, rows, log):
    p = os.path.join(folder, REPORT_NAME)
    new = not os.path.exists(p)
    enc = 'utf-8-sig' if new else file_encoding(p)
    pad = _PADS[1] if enc == 'gbk' else _PADS[0]
    try:
        with open(p, 'a', encoding=enc, errors='replace', newline='') as f:
            w = csv.writer(f)
            if new:
                w.writerow(REPORT_HEAD)
            w.writerows([[safe_cell(c, pad) for c in r] for r in rows])
        return True
    except PermissionError:
        log('　　「%s」被 Excel 打开着，写不进记录。关掉它，下一个视频会一起补上。' % REPORT_NAME)
        return False
    except OSError as e:  # 网络盘暂时断开之类：先留着，下一个视频一起补上
        log('　　「%s」暂时写不进去（%s），下一个视频会一起补上。' % (REPORT_NAME, str(e)[:60]))
        return False


def move_to_reject(folder, rel):
    """挪进旁边的「已筛掉」文件夹（同名的加编号）。只改名、不复制：视频正被播放器打开着就挪不动，
    这时直接报错（原来先复制一份再删原文件，删不掉时「已筛掉」里会多出一份一样的）"""
    src = os.path.join(folder, rel)
    dst_dir = os.path.join(os.path.dirname(src), REJECT_DIR)
    os.makedirs(dst_dir, exist_ok=True)
    name = os.path.basename(src)
    base, ext = os.path.splitext(name)
    for i in range(10000):
        dst = os.path.join(dst_dir, name if i == 0 else '%s (%d)%s' % (base, i, ext))
        if os.path.lexists(dst):
            continue
        try:
            os.rename(src, dst)
            return dst
        except FileExistsError:
            continue  # 刚好有同名的冒出来
        except OSError as e:
            # 「已筛掉」在另一个盘上（被做成了链接）才需要复制；复制完原文件删不掉，就把复制的删掉
            if getattr(e, 'winerror', None) != 17 and e.errno != errno.EXDEV:
                raise
            shutil.copy2(src, dst)
            try:
                os.unlink(src)
            except OSError:
                try:
                    os.unlink(dst)
                except OSError:
                    pass
                raise
            return dst
    raise OSError('「%s」里同名的视频太多了' % REJECT_DIR)


# ---------------------------------------------------------------- 筛选记忆
# 查过的视频按「指纹」记在软件根目录的 筛选记忆.txt 里。视频挪到别的文件夹、改了名字，指纹都不变，
# 所以换个地方也认得出来。窗口程序（Memory.cs）读写同一个文件、算同一种指纹，改的时候两边一起改。
FP_CHUNK = 64 * 1024
MEMORY_FIELDS = ('time', 'result', 'fp', 'name', 'folder', 'checks', 'reason')
MEMORY_HEAD = ('# Bxe 的筛选记忆：查过的视频按内容记在这里，挪了文件夹、改了名字也认得出来，不会重复查。\r\n'
               '# 每行：时间、结果、指纹、文件名、所在文件夹、查了什么、原因。不要手动改；要清空，在「筛选规则」里点「清空」。\r\n')
CLEARED_MARK = '# 清空时间：'


def fingerprint(path):
    """视频的指纹：文件大小 + 开头和结尾各 64KB 内容的 SHA-1。
    挪到别的文件夹、改名字都不变；剪过、重新导出过就变了"""
    size = os.path.getsize(path)
    h = hashlib.sha1()
    with open(path, 'rb') as f:
        if size <= 2 * FP_CHUNK:
            h.update(f.read())
        else:
            h.update(f.read(FP_CHUNK))
            f.seek(size - FP_CHUNK)
            h.update(f.read(FP_CHUNK))
    return '%d-%s' % (size, h.hexdigest())


def fingerprint_or_none(path):
    try:
        return fingerprint(path)
    except OSError:
        return None


def _pkey(path):
    """比路径用：大小写、斜杠方向、多余的 . 都不算"""
    return os.path.normcase(os.path.normpath(path))


def settled(path):
    """看着已经下载完了：不是空文件，最近 5 秒没变过。和 is_stable 不同，这里不等"""
    try:
        st = os.stat(path)
        return st.st_size > 0 and time.time() - st.st_mtime > 5
    except OSError:
        return False


class Memory:
    """筛选记忆。文件只往后追加，同一个指纹以最后一行为准；最后一行是「忘记」（点过重新检查）的就当没记过"""

    def __init__(self, path=MEMORY_PATH):
        self.path = path
        self.by_fp = {}
        self.by_path = {}   # 完整路径（_pkey）-> 这个位置上最近一次记的指纹
        self.cleared = ''   # 上次清空的时间：比这早的筛选记录不往回补
        self.broken = False
        try:
            with open(path, encoding='utf-8-sig', errors='replace') as f:
                for line in f:
                    line = line.rstrip('\r\n')
                    if line.startswith(CLEARED_MARK):
                        self.cleared = line[len(CLEARED_MARK):].strip()
                    elif line and not line.startswith('#'):
                        self._fold(line.split('\t'))
        except FileNotFoundError:
            pass
        except OSError:
            self.broken = True

    def _fold(self, parts):
        if len(parts) < 3 or not parts[2]:
            return
        e = dict(zip(MEMORY_FIELDS, parts + [''] * (len(MEMORY_FIELDS) - len(parts))))
        if e['result'] == '忘记':
            self.by_fp.pop(e['fp'], None)
        else:
            self.by_fp[e['fp']] = e
        if e['name']:
            self.by_path[_pkey(os.path.join(e['folder'], e['name']))] = e['fp']

    def get(self, fp):
        return self.by_fp.get(fp)

    def fp_at(self, path):
        """这个位置上最近一次记的指纹（不管当时是什么结果），没记过是 None"""
        return self.by_path.get(_pkey(path))

    def before_clear(self, when):
        """这条记录是不是点「清空」以前的（时间认不出来的也当以前的）"""
        if not self.cleared:
            return False
        w, c = _when(when), _when(self.cleared)
        return w is None or c is None or w <= c

    def add(self, fp, result, path, checks='', reason='', when=None):
        e = {'time': when or datetime.now().strftime('%Y-%m-%d %H:%M:%S'), 'result': result, 'fp': fp,
             'name': os.path.basename(path), 'folder': os.path.dirname(path), 'checks': checks,
             'reason': re.sub(r'[\t\r\n]+', ' ', reason or '')}
        parts = [e[k] for k in MEMORY_FIELDS]
        self._fold(parts)
        if self.broken:
            return False
        try:
            new = not os.path.exists(self.path)
            with open(self.path, 'a', encoding='utf-8', newline='') as f:
                if new:
                    f.write(MEMORY_HEAD)
                f.write('\t'.join(parts) + '\r\n')
            return True
        except OSError:
            return False


def memory_action(entry, opts):
    """之前查过的视频又出现了（entry 是筛选记忆里它最近的一条），这次怎么处理。返回：
        'skip'    不查，算通过（筛选记录里写「保留 · 历史通过」，旧版本写的是「之前查过」）
        'reject'  不查，直接挪进「已筛掉」，原因沿用上次的
        'check'   照常重新查一遍
    entry['result']  上次的结果：保留 / 筛掉 / 放回（放回 = 筛错了、手动放回来的）
    entry['time']    上次查的时间，比如 '2026-11-07 21:30:05'
    entry['checks']  上次查了什么：'画面+语音' / '画面' / '语音'；空的是旧版本留下的记录，不知道查了什么
    entry['reason']  上次筛掉的原因，比如 '画面有抖音号、语音说了价格'
    opts['frame'] / opts['audio']  这次勾没勾「画面」「语音」
    窗口里「待检查」的个数是按「保留、放回 → skip，其他 → check」算的（Memory.cs 的 Skips），
    这里改了规则，那边也要跟着改，不然个数会对不上。"""
    # 通过的（保留、手动放回）不再查；筛掉过的又出现了（多半是手动从「已筛掉」拖出来的），重新查一遍
    if entry['result'] in ('保留', '放回'):
        return 'skip'
    return 'check'


def memo_note(entry, path):
    """历史通过的视频，上次是什么时候、在哪儿查的：'2026-11-07 21:30 查过（在「密封毛条」）'"""
    when = (entry.get('time') or '')[:16]
    what = '手动放回过' if entry.get('result') == '放回' else '查过'
    note = ('%s %s' % (when, what)).strip()
    old = (entry.get('folder') or '').rstrip('\\/')
    if old and os.path.normcase(old) != os.path.normcase(os.path.dirname(path).rstrip('\\/')):
        note += '（在「%s」）' % (os.path.basename(old) or old)
    return note


def downloads_in(folder, recursive):
    """文件夹里边下边写的临时文件（浏览器的 .crdownload 之类）-> (大小, 修改时间)。
    大小一个个去读：正在写的文件，列文件夹时看到的大小可能还是旧的"""
    out = {}
    try:
        for rel, e in _files(folder, recursive):
            if e.name.lower().endswith(DOWNLOAD_EXT):
                try:
                    st = os.stat(os.path.join(folder, rel))
                except OSError:
                    continue
                out[rel] = (st.st_size, st.st_mtime_ns)
    except OSError:
        pass
    return out


def beside(rel, dl, now=None):
    """视频旁边名字是「视频名.xxx」的下载临时文件里，10 分钟内还动过的（再早的是以前没下完扔下的）。
    有的话这个视频还没下完：火狐、浏览器存到选好的文件夹时，先建一个空的视频文件，内容写在旁边；
    有的下载软件直接往视频里写，旁边放一个「视频名.aria2」记进度"""
    now = time.time() if now is None else now
    pre = rel.lower() + '.'
    return {k: v for k, v in dl.items() if k.lower().startswith(pre) and now - v[1] / 1e9 < 600}


def backfill(folder, records, memory):
    """筛选记录里保留了、筛选记忆里还没记过这个位置的视频（旧版本查过的）补记进去，以后挪走了也认得出来。
    点过「清空」的话，清空以前的记录不补。记过这个位置的不补：那里现在要是换成了别的视频，
    补进去就成了「没查过却算通过」。返回补了几个"""
    added = 0
    for rel, (res, when) in records.items():
        if res not in ('保留', '放回') or memory.before_clear(when):
            continue
        path = os.path.join(folder, rel)
        if memory.fp_at(path):
            continue
        try:
            fp = fingerprint(path)
        except OSError:
            continue  # 视频已经不在这儿了
        if memory.get(fp) is None and memory.add(fp, res, path, when=when or None):
            added += 1
    return added


def replaced(folder, records, vids, memory):
    """筛选记录里记着、但这个位置上现在已经是另一个视频的（挪走以后又下了个同名的），返回相对路径。
    保留、放回的：筛选记忆里记着这个位置上那个视频的大小，现在大小不一样了就是换了；
    筛掉的：原来那个已经挪进了「已筛掉」，这里又有了同名的，筛选记忆里没有它的指纹就是新的
    （有的话多半是手动从「已筛掉」拖回来的，和以前一样不再查）。
    筛选记忆读不了、或者是点「清空」以前的记录，没法比，照旧不查"""
    out = []
    if memory.broken:
        return out
    for rel, (res, when) in records.items():
        st = vids.get(rel)
        if st is None or memory.before_clear(when):
            continue
        path = os.path.join(folder, rel)
        if res in ('保留', '放回'):
            fp = memory.fp_at(path)
            if fp and not fp.startswith('%d-' % st[0]):
                out.append(rel)
        elif res == '筛掉':
            fp = fingerprint_or_none(path)
            if fp and memory.get(fp) is None:
                out.append(rel)
    return sorted(out)


def run_folder(folder, opts, engines, stop, log, emit_ev):
    """opts: frame/audio/watch/auto_stop/recursive；engines: dict 放 ocr/asr（懒加载，重复使用）"""
    cfg = Config()
    workers, threads, asr_threads = cpu_plan(opts['frame'])
    if opts['frame'] and engines.get('ocr') is None:
        log('正在加载文字识别……')
        engines['ocr'] = OcrPool(workers, threads)
    if opts['audio'] and engines.get('asr') is None:
        log('正在加载语音识别（模型 %s）……' % cfg.model)
        engines['asr'] = AsrEngine(cfg.model, log, asr_threads)
    ocr = engines.get('ocr') if opts['frame'] else None
    asr = engines.get('asr') if opts['audio'] else None
    cfg.judge = make_judge(cfg, log)
    if cfg.judge:
        log('AI 判断词义：开着（%s）。命中关键词时会看整句话的意思。' % cfg.judge.model)
    emit_ev('READY', '')

    records = load_done(folder)
    done = set(records)
    last = {rel: res for rel, (res, _) in records.items()}   # 每个位置上最近一次的结果
    memory = Memory()
    if memory.broken:
        log('「筛选记忆.txt」读不了，这次先不用筛选记忆。')
    else:
        n = backfill(folder, records, memory)
        if n:
            log('筛选记录里以前查过的 %d 个视频，补记进了筛选记忆。' % n)
    checks = '+'.join(name for name, on in (('画面', opts['frame']), ('语音', opts['audio'])) if on)
    pending_rows = []
    kept = rejected = remembered = 0
    waiting = {}   # 还没下载完的视频 -> (第一次看到它没下完的时间, 当时的样子, 最后一次变化的时间)
    # 处理过的视频当时的样子 (大小, 修改时间)，挪走了的是 None。之后变了（换成了同名的新视频、刚下完），
    # 等它不再变了重新看一遍。第一次打开文件夹时填上
    seen = None
    vids = {}
    announced_wait = False
    lost_since = None   # 文件夹从什么时候起打不开
    last_todo = -1
    # 查完自动停止：查完以后文件夹 idle_secs 秒没有动静（没有新视频，也没有正在变大的下载文件）就结束
    auto_stop = bool(opts.get('auto_stop'))
    idle_secs = cfg.idle_minutes * 60.0
    idle_since = None   # 从什么时候起没有动静
    idle_seen = None    # 上次看到的文件夹样子：(视频, 下载中的临时文件和大小)
    idle_shown = None   # 上次告诉窗口的等待状态，变了才再告诉

    def settle(rel, result, st):
        """这个视频这次处理完了。result：这个位置上的结果（先不等了的是 None）；st：它现在的样子，挪走了是 None"""
        done.add(rel)
        last[rel] = result
        seen[rel] = st

    def same_file(rel, path):
        """处理过的视频变了以后，是不是还是原来那个：内容和筛选记忆里这个位置记的一样（只是被碰了一下），
        或者是筛掉以后又被手动拖回来的（和以前一样不再查）。不是的话要重新查"""
        if memory.broken:
            return False
        fp = fingerprint_or_none(path)
        if not fp:
            return False
        entry = memory.get(fp)
        if entry is None:
            return False
        return memory.fp_at(path) == fp or (entry['result'] == '筛掉' and last.get(rel) == '筛掉')

    def from_memory(rel, fp):
        """筛选记忆里有这个视频，就按 memory_action 处理。返回 True 表示处理完了，不用再查"""
        nonlocal rejected, remembered
        entry = memory.get(fp)
        if entry is None:
            return False
        action = memory_action(entry, opts)
        if action not in ('skip', 'reject'):
            return False
        path = os.path.join(folder, rel)
        now = datetime.now().strftime('%Y-%m-%d %H:%M:%S')
        result = {'rel': rel, 'time': now, 'items': [], 'moved': '', 'memo': True}
        note = ''
        if action == 'skip':
            remembered += 1
            why = '历史通过'
            note = memo_note(entry, path)
            pending_rows.append([now, rel, '保留', why, note, ''])
            # 记下它现在的位置（结果、时间还是上次的），下次补记时不用再读文件
            memory.add(fp, entry['result'], path, entry['checks'], entry['reason'], entry['time'])
            result['result'] = '保留'
        else:
            why = '之前筛掉过' + ('：' + entry['reason'] if entry['reason'] else '')
            try:
                result['moved'] = move_to_reject(folder, rel)
                rejected += 1
                log('筛掉（%s）：%s' % (why, rel))
                pending_rows.append([now, rel, '筛掉', why, '', ''])
                result['result'] = '筛掉'
            except OSError as e:
                log('%s 要筛掉（%s），但挪不动（是不是正在播放？），请手动处理：%s' % (rel, why, e))
                why = '要筛掉但挪不动：' + why
                pending_rows.append([now, rel, '出错', why, '', ''])
                result['result'] = '出错'
        result['items'] = [{'reason': why, 'hit': note, 'at': ''}]
        settle(rel, result['result'], None if result['moved'] else vids.get(rel))
        emit_ev('RESULT', json.dumps(result, ensure_ascii=False))
        return True

    def still_waiting(rel, path, near):
        """还没下载完的视频要不要接着等（near：旁边正在写的下载临时文件）。一直是空文件、旁边也没有动静，
        超过 1 分钟的；或者等了半小时还没下完的：先不等了，它之后再变会重新查"""
        now = time.time()
        try:
            size = os.path.getsize(path)
        except OSError:
            size = -1
        look = (size, tuple(sorted(near.items())))
        first, last_look, changed = waiting.get(rel, (now, look, now))
        if look != last_look:
            changed = now
        waiting[rel] = (first, look, changed)
        if size <= 0 and now - changed > EMPTY_WAIT:
            return False
        return now - first < 1800

    while not stop.is_set():
        try:
            vids = scan_videos(folder, opts['recursive'])
        except OSError as e:
            # 网络盘、移动硬盘暂时断开：自动检查模式下等它恢复，不直接停掉
            if not opts['watch']:
                raise
            now = time.time()
            if lost_since is None:
                log('视频文件夹暂时打不开（%s），等它恢复后接着查……' % str(e)[:60])
                lost_since = now
            elif auto_stop and now - lost_since >= max(idle_secs, 60.0):
                # 查完自动停止：一直打不开也是没有新视频，不一直等下去（窗口里显示「出错停止」和原因）
                raise RuntimeError('视频文件夹一直打不开（%s）' % str(e)[:80])
            stop.wait(5)
            continue
        if lost_since is not None:
            log('视频文件夹又能打开了，接着查。')
            lost_since = None
        if seen is None:
            again = replaced(folder, records, vids, memory)
            if again:
                done.difference_update(again)
                log('%d 个视频换成了同名的新视频（和筛选记录里记的不是同一个），这次照常检查：%s'
                    % (len(again), '、'.join(again[:3]) + ('……' if len(again) > 3 else '')))
            seen = {rel: vids.get(rel) for rel in done}
        # 处理过的视频变了：等它不再变了，不是原来那个（同名的新视频、刚下完的）就重新查
        for rel in [r for r in done if r in vids and vids[r] != seen.get(r)]:
            path = os.path.join(folder, rel)
            if not settled(path):
                continue
            if same_file(rel, path):
                seen[rel] = vids[rel]
            else:
                done.discard(rel)
                log('「%s」变了（换成了同名的新视频，或者刚下完），重新检查。' % rel)
        videos = sorted(vids)
        todo = [v for v in videos if v not in done]
        # 先和筛选记忆对一遍，之前查过的不用排队。还在下载的先不管，下完了下面检查前会再对一次
        hits = 0
        for rel in todo:
            if stop.is_set():
                break
            path = os.path.join(folder, rel)
            if settled(path):
                fp = fingerprint_or_none(path)
                if fp and from_memory(rel, fp):
                    hits += 1
        if hits:
            log('%d 个视频是历史通过的（以前查过没问题），跳过没有再查。' % hits)
            if write_report(folder, pending_rows, log):
                pending_rows = []
            todo = [v for v in todo if v not in done]
        if not todo:
            if not opts['watch']:
                break
            now = time.time()
            dl = downloads_in(folder, opts['recursive'])
            look = (frozenset(vids.items()), dl)   # 视频（连大小和修改时间）和下载中的临时文件
            # 正在下载：下载中的临时文件新出现了，或者比上次看到时变大了
            growing = sum(1 for k, s in dl.items() if idle_seen is None or idle_seen[1].get(k) != s)
            if idle_since is None or look != idle_seen:
                idle_since = now
            idle_seen = look
            if not announced_wait:
                if auto_stop:
                    wait_text = '%s没有新视频就自动停止' % (
                        ('%g 分钟' % cfg.idle_minutes) if idle_secs > 0 else '马上')
                else:
                    wait_text = '点「停止」结束'
                log('都查完了，正在等新视频……（%s）' % wait_text)
                announced_wait = True
                last_todo = -1
            left = idle_secs - (now - idle_since)
            if auto_stop and left <= 0 and not growing:
                log('查完了，文件夹里也没有新视频，自动停止。')
                break
            state = ('下载', growing) if growing else ('等', idle_since if auto_stop else None)
            if state != idle_shown:
                idle_shown = state
                emit_ev('IDLE', json.dumps({'stop_in': int(math.ceil(left)) if auto_stop else -1,
                                            'downloading': growing}))
            stop.wait(min(3.0, max(0.5, left)) if auto_stop else 3.0)
            continue
        if len(todo) != last_todo:
            log('有 %d 个视频要查。' % len(todo))
            last_todo = len(todo)
        announced_wait = False
        idle_since = idle_seen = idle_shown = None
        emit_ev('QUEUE', json.dumps({'todo': len(todo)}))

        dl = downloads_in(folder, opts['recursive'])
        handled = 0
        for rel in todo:
            if stop.is_set():
                break
            path = os.path.join(folder, rel)
            near = beside(rel, dl)
            if near or not is_stable(path):
                if not still_waiting(rel, path, near):
                    log('先跳过（一直是空文件，或者一直在变化）：%s。它之后再有变化，会重新检查。' % rel)
                    waiting.pop(rel, None)
                    settle(rel, None, vids.get(rel))
                continue  # 还在下载，下一轮再查
            waiting.pop(rel, None)
            handled += 1
            st0 = vids.get(rel)
            fp = fingerprint_or_none(path)
            if fp and from_memory(rel, fp):
                if write_report(folder, pending_rows, log):
                    pending_rows = []
                continue
            log('检查：%s' % rel)
            emit_ev('FILE', rel)
            t0 = time.time()
            now = datetime.now().strftime('%Y-%m-%d %H:%M:%S')
            prog = Progress(lambda stage, pct: emit_ev('PROG', json.dumps({'stage': stage, 'pct': pct},
                                                                          ensure_ascii=False)))
            result = {'rel': rel, 'time': now, 'items': [], 'moved': ''}
            if cfg.judge:
                cfg.judge.start_video()
            try:
                found = check_video(path, cfg, ocr, asr, stop, log, prog)
            except Exception as e:
                sys.stderr.write('检查 %s 出错：\n%s\n' % (rel, traceback.format_exc()))
                log('　　出错了，跳过：%s' % str(e)[:80])
                pending_rows.append([now, rel, '出错', str(e)[:200], '', ''])
                settle(rel, '出错', st0)
                result.update(result='出错', items=[{'reason': str(e)[:200], 'hit': '', 'at': ''}])
                emit_ev('RESULT', json.dumps(result, ensure_ascii=False))
                emit_ev('DONE', rel)
                continue
            if found is None:
                break  # 被停止，这个视频不记录
            result['secs'] = round(time.time() - t0, 1)
            if found:
                try:
                    result['moved'] = move_to_reject(folder, rel)
                except OSError as e:
                    log('　　要筛掉，但挪不动（是不是正在播放？），请手动处理：%s' % e)
                    why = '要筛掉但挪不动：' + '、'.join(found)
                    pending_rows.append([now, rel, '出错', why, '', ''])
                    settle(rel, '出错', st0)
                    result.update(result='出错', items=[{'reason': why, 'hit': '', 'at': ''}])
                    emit_ev('RESULT', json.dumps(result, ensure_ascii=False))
                    emit_ev('DONE', rel)
                    continue
                rejected += 1
                result['result'] = '筛掉'
                for reason, (hit, sec) in found.items():
                    log('　　筛掉：%s「%s」，在 %s' % (reason, hit, fmt_t(sec)))
                    pending_rows.append([now, rel, '筛掉', reason, hit, fmt_t(sec)])
                    result['items'].append({'reason': reason, 'hit': hit, 'at': fmt_t(sec)})
                if fp:
                    memory.add(fp, '筛掉', result['moved'], checks, '、'.join(found))
                settle(rel, '筛掉', None)
            else:
                kept += 1
                log('　　保留（用时 %d 秒）' % (time.time() - t0))
                # AI 判断「不是那个意思」的词记在原因里，看记录就知道为什么没筛
                why = ''
                if cfg.judge and cfg.judge.overturned:
                    words = []
                    for w, _ in cfg.judge.overturned:
                        if w not in words:
                            words.append(w)
                    why = AI_NOT + '、'.join(words[:3]) + ('……' if len(words) > 3 else '')
                    result['items'] = [{'reason': why, 'hit': cfg.judge.overturned[0][1][:40], 'at': ''}]
                pending_rows.append([now, rel, '保留', why, result['items'][0]['hit'] if why else '', ''])
                result['result'] = '保留'
                if fp:
                    memory.add(fp, '保留', path, checks)
                settle(rel, '保留', st0)
            if write_report(folder, pending_rows, log):
                pending_rows = []
            emit_ev('RESULT', json.dumps(result, ensure_ascii=False))
            emit_ev('DONE', rel)

        if not opts['watch']:
            # 单次模式：还在下载的文件等一下再查
            left = [v for v in scan_videos(folder, opts['recursive']) if v not in done]
            if not left:
                break
            stop.wait(2)
        elif not handled:
            stop.wait(2)  # 这一轮的视频都还在下载，歇一下再看，不空转

    if pending_rows:
        write_report(folder, pending_rows, log)
    skipped = '，历史通过的 %d 个跳过没查' % remembered if remembered else ''
    log('结束：本轮保留 %d 个，筛掉 %d 个%s。筛掉的在「%s」文件夹里。' % (kept, rejected, skipped, REJECT_DIR))


# ---------------------------------------------------------------- 识别进程
# 认字、听语音放在单独的进程里跑：识别组件就算崩了，窗口也不会跟着闪退，
# 窗口会记下是哪个视频出的问题，然后自动重开识别进程接着查下一个。
_out_lock = threading.Lock()


def emit(kind, text=''):
    try:
        line = '%s\t%s\n' % (kind, str(text).replace('\r', '').replace('\n', '\x1f'))
        with _out_lock:
            sys.stdout.write(line)
            sys.stdout.flush()
    except Exception:
        pass


def _parent_alive(pid):
    """窗口进程还在不在（窗口被强行关掉时，识别进程也要跟着退出）"""
    if not pid:
        return True
    if os.name != 'nt':
        try:
            os.kill(pid, 0)
            return True
        except OSError:
            return False
    import ctypes
    k = ctypes.WinDLL('kernel32', use_last_error=True)
    h = k.OpenProcess(0x00100000, False, pid)  # 只要「等待」权限
    if not h:
        return ctypes.get_last_error() != 87  # 87 = 没有这个进程
    try:
        return k.WaitForSingleObject(h, 0) == 0x102  # 0x102 = 还在运行
    finally:
        k.CloseHandle(h)


def _watch_stop(stop, stop_file, parent_pid):
    # 注意：不能用一个线程一直等着读窗口发来的文字。
    # 在 Windows 上，那样会让别的线程加载识别组件时永远卡住（卡在「正在加载文字识别」）。
    # 所以改成：窗口要停止时建一个标记文件，这里每半秒看一眼。
    while not stop.is_set():
        if (stop_file and os.path.exists(stop_file)) or not _parent_alive(parent_pid):
            stop.set()
            break
        time.sleep(0.5)


def _use_fake_engines():
    """只在开发测试时用（设了环境变量才生效）：不加载真的识别组件"""
    global OcrEngine, AsrEngine, check_video

    class _Fake:
        def __init__(self, *a, **k):
            time.sleep(0.5)
    OcrEngine = AsrEngine = _Fake

    def fake_check(path, cfg, ocr, asr, stop, log, prog):
        name = os.path.basename(path)
        if 'crash' in name:
            # 模拟识别组件崩溃：进程直接没了，窗口看到的退出代码和真崩溃一样（0xC0000005）。
            # 不能用 ctypes 读空地址：Windows 上 ctypes 会把它接住，变成普通的出错，进程还活着
            os._exit(0xC0000005 - (1 << 32))   # 参数是有符号的 32 位整数
        steps = 10 if 'slow' in name else 4
        for i in range(steps):
            if stop.is_set():
                return None
            time.sleep(0.15)
            prog('画面' if i < steps // 2 else '语音', (i + 1) * 100.0 / steps, True)
        if 'price' in name:
            return {'画面写了价格': ('9.9元', 3)}
        if 'douyin' in name:
            return {'画面有抖音号': ('抖音号', 1), '语音说了价格': ('九块九（原话：只要九块九）', 7)}
        return {}
    check_video = fake_check


def worker_main(arg):
    import faulthandler
    faulthandler.enable()  # 真崩溃时把位置写进运行日志
    if os.environ.get('SUCAI_FAKE_ENGINES') == '1':
        _use_fake_engines()
    opts = json.loads(os.environ.get('SUCAI_JOB', '{}') if arg == '-' else arg)
    stop = threading.Event()
    threading.Thread(target=_watch_stop, args=(stop, opts.get('stop_file'), opts.get('parent_pid')),
                     daemon=True).start()

    def log(m):
        emit('LOG', m)
    try:
        run_folder(opts['folder'], opts, {}, stop, log, emit)
    except Exception as e:
        sys.stderr.write(traceback.format_exc())
        log('出错停止了：%s' % str(e)[:200])
        if isinstance(e, ImportError):
            log('识别组件不全。把软件重新解压一份再试。')
        emit('FAIL', str(e)[:300])
        return 2
    return 0


def check_main(name):
    """逐项检查组件，每项单独运行。软件里「检查组件」和打包时的自检会用到"""
    import faulthandler
    faulthandler.enable()
    cfg = Config()
    if name == 'onnx':
        import glob
        import importlib.util
        import onnxruntime as ort
        print('运算组件版本 %s' % ort.__version__)
        spec = importlib.util.find_spec('rapidocr_onnxruntime')  # 只找位置，不加载
        models = sorted(glob.glob(os.path.join(os.path.dirname(spec.origin), 'models', '*.onnx'))) if spec else []
        if models:
            ort.InferenceSession(models[0], providers=['CPUExecutionProvider'])
    elif name == 'cv2':
        import numpy as np
        import cv2
        cv2.cvtColor(np.zeros((8, 8, 3), np.uint8), cv2.COLOR_BGR2GRAY)
    elif name == 'av':
        import av  # noqa: F401
    elif name == 'ocr':
        import numpy as np
        ocr = OcrEngine()
        ocr(np.full((120, 360, 3), 255, dtype=np.uint8), cfg.min_score)
    elif name == 'asr':
        import numpy as np
        asr = AsrEngine(cfg.model, print)
        segs, _ = asr.model.transcribe(np.zeros(16000, dtype=np.float32), language='zh')
        list(segs)
    else:
        print('不认识的检查项：%s' % name)
        return 2
    print('%s 正常' % name)
    return 0


def scan_main(path):
    """开发测试用：直接查一个视频，把结果打印出来（不挪文件）"""
    cfg = Config()
    stop = threading.Event()
    workers, threads, asr_threads = cpu_plan()
    pool = OcrPool(workers, threads)
    asr = AsrEngine(cfg.model, print, asr_threads)
    t0 = time.time()
    found = check_video(path, cfg, pool, asr, stop, print, Progress(None))
    print(json.dumps({k: [v[0], fmt_t(v[1])] for k, v in found.items()}, ensure_ascii=False))
    print('用时 %.1f 秒' % (time.time() - t0))
    return 0


if __name__ == '__main__':
    if len(sys.argv) > 2 and sys.argv[1] == '--worker':
        sys.exit(worker_main(sys.argv[2]))
    if len(sys.argv) > 2 and sys.argv[1] in ('--check', '--scan'):
        try:
            sys.exit((check_main if sys.argv[1] == '--check' else scan_main)(sys.argv[2]))
        except Exception:
            traceback.print_exc()
            sys.exit(2)
    print('这是 Bxe 的识别引擎，请双击「Bxe.exe」打开软件。')
    sys.exit(1)
