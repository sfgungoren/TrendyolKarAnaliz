using System.IO;
using System.Text;
using DevExpress.Utils.Svg;

namespace TrendyolKarAnaliz.UI.Helpers;

/// <summary>
/// Koyu SaaS arayüzü için yüksek DPI uyumlu, keskin gömülü vektör SVG ikon fabrikası.
/// </summary>
public static class IkonYardimcisi
{
    private const string Turuncu = "#FF6000";
    private const string AcikGri = "#E2E8F0";
    private const string Yesil = "#10B981";
    private const string Mavi = "#3B82F6";
    private const string Mor = "#A78BFA";
    private const string Sari = "#F59E0B";

    public static SvgImage Dashboard() => Olustur(
        $"<rect x='3' y='3' width='8' height='8' rx='1.5' fill='{Turuncu}'/>" +
        $"<rect x='13' y='3' width='8' height='5' rx='1.5' fill='{AcikGri}'/>" +
        $"<rect x='13' y='10' width='8' height='11' rx='1.5' fill='{Mavi}'/>" +
        $"<rect x='3' y='13' width='8' height='8' rx='1.5' fill='{AcikGri}'/>");

    public static SvgImage Urunler() => Olustur(
        $"<path d='M12 2L3 6.5v11L12 22l9-4.5v-11L12 2z' fill='none' stroke='{Turuncu}' stroke-width='2' stroke-linejoin='round'/>" +
        $"<path d='M3 6.5L12 11l9-4.5M12 11v11' fill='none' stroke='{AcikGri}' stroke-width='1.8'/>");

    public static SvgImage Setler() => Olustur(
        $"<path d='M12 2L2 7l10 5 10-5-10-5z' fill='{Turuncu}'/>" +
        $"<path d='M2 12l10 5 10-5M2 17l10 5 10-5' fill='none' stroke='{AcikGri}' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'/>");

    public static SvgImage Kampanyalar() => Olustur(
        $"<path d='M20.59 13.41l-7.17 7.17a2 2 0 0 1-2.83 0L2 12V2h10l8.59 8.59a2 2 0 0 1 0 2.82z' fill='none' stroke='{Turuncu}' stroke-width='2'/>" +
        $"<circle cx='7' cy='7' r='1.7' fill='{AcikGri}'/>");

    public static SvgImage Hakedis() => Olustur(
        $"<rect x='2' y='5' width='20' height='14' rx='2' fill='none' stroke='{Yesil}' stroke-width='2'/>" +
        $"<line x1='2' y1='10' x2='22' y2='10' stroke='{AcikGri}' stroke-width='2'/>" +
        $"<circle cx='17' cy='14.5' r='1.5' fill='{Turuncu}'/>");

    public static SvgImage TrendyolApi() => Olustur(
        $"<path d='M18 10h-1.26A8 8 0 1 0 9 20h9a5 5 0 0 0 0-10z' fill='none' stroke='{Turuncu}' stroke-width='2' stroke-linejoin='round'/>" +
        $"<path d='M12 12v6m-2.5-2.5L12 18l2.5-2.5' fill='none' stroke='{Yesil}' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'/>");

    public static SvgImage Tarifeler() => Olustur(
        $"<rect x='3' y='3' width='18' height='18' rx='2' fill='none' stroke='{Mavi}' stroke-width='2'/>" +
        $"<line x1='3' y1='9' x2='21' y2='9' stroke='{AcikGri}' stroke-width='1.8'/>" +
        $"<line x1='3' y1='15' x2='21' y2='15' stroke='{AcikGri}' stroke-width='1.8'/>" +
        $"<line x1='9' y1='9' x2='9' y2='21' stroke='{AcikGri}' stroke-width='1.8'/>");

    public static SvgImage YapayZeka() => Olustur(
        $"<path d='M12 2l2.4 6.6L21 11l-6.6 2.4L12 20l-2.4-6.6L3 11l6.6-2.4L12 2z' fill='{Mor}'/>" +
        $"<circle cx='19' cy='5' r='1.5' fill='{Turuncu}'/>");

    public static SvgImage Rapor() => Olustur(
        $"<path d='M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z' fill='none' stroke='{Turuncu}' stroke-width='2'/>" +
        $"<polyline points='14 2 14 8 20 8' fill='none' stroke='{AcikGri}' stroke-width='2'/>" +
        $"<line x1='8' y1='13' x2='16' y2='13' stroke='{AcikGri}' stroke-width='1.8'/>" +
        $"<line x1='8' y1='17' x2='13' y2='17' stroke='{AcikGri}' stroke-width='1.8'/>");

    public static SvgImage Yenile() => Olustur(
        $"<polyline points='23 4 23 10 17 10' fill='none' stroke='{AcikGri}' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'/>" +
        $"<path d='M20.49 15a9 9 0 1 1-2.12-9.36L23 10' fill='none' stroke='{Yesil}' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'/>");

    public static SvgImage Bildirim(bool uyariVar) => Olustur(
        $"<path d='M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9' fill='none' stroke='{(uyariVar ? Sari : AcikGri)}' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'/>" +
        $"<path d='M13.73 21a2 2 0 0 1-3.46 0' fill='none' stroke='{AcikGri}' stroke-width='2' stroke-linecap='round'/>" +
        (uyariVar ? $"<circle cx='18.5' cy='5.5' r='3.5' fill='#EF4444'/>" : string.Empty));

    private static SvgImage Olustur(string innerSvg)
    {
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' width='20' height='20'>{innerSvg}</svg>";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(svg));
        return SvgImage.FromStream(ms);
    }
}
