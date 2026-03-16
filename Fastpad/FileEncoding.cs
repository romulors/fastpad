namespace Fastpad;

public enum FileEncoding
{
    UTF8,      // UTF-8 without BOM
    UTF8BOM,   // UTF-8 with BOM
    UTF16LE,   // UTF-16 Little Endian
    UTF16BE,   // UTF-16 Big Endian
    ANSI       // System default (Windows-1252 / regional)
}
