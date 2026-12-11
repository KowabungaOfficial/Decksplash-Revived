# DeckSplash Revival 1.5 - makes files/Decksplash_Data/globalgamemanagers from the game's original one.
# Three values in the PlayerSettings object (file offset 4096, 505 bytes, Unity 5.5.1f1) are changed:
#   (1.9.2: the start-up logo - Bossa Studios - is kept; 1.5 to 1.9.1 also set m_ShowUnitySplashScreen +108 to 0)
#   forceSingleInstance      +337  1 -> 0   (1.9.4) more than one copy of the game can run ("Test Online Play.bat";
#                                           the game's own setting stopped the second one: "Player is already running")
#   d3d9FullscreenMode       +356  1 -> 0   "fullscreen" = exclusive fullscreen instead of a borderless window
#   d3d11FullscreenMode      +360  1 -> 0   (Borderless Window is done by the mod itself; see mod/Display.cs)
# The file keeps its size; nothing else changes.
#   python3 patch_globalgamemanagers.py <original globalgamemanagers> <output>
import hashlib, struct, sys

ORIGINAL_MD5 = "df25d44df0c44d0c0a7cd647e6293cb9"
PLAYER_SETTINGS = 4096
EDITS = [(337, 1, b"\x01", b"\x00"), (356, 4, struct.pack("<i", 1), struct.pack("<i", 0)), (360, 4, struct.pack("<i", 1), struct.pack("<i", 0))]

src, dst = sys.argv[1], sys.argv[2]
data = bytearray(open(src, "rb").read())
if hashlib.md5(data).hexdigest() != ORIGINAL_MD5:
    sys.exit("not the original Decksplash globalgamemanagers (md5 differs)")
for off, size, old, new in EDITS:
    at = PLAYER_SETTINGS + off
    if bytes(data[at:at + size]) != old:
        sys.exit("unexpected bytes at %d" % at)
    data[at:at + size] = new
open(dst, "wb").write(data)
print("wrote", dst, hashlib.md5(data).hexdigest())
