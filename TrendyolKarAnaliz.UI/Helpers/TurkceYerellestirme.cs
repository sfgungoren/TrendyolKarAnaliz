using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid.Localization;

namespace TrendyolKarAnaliz.UI.Helpers;

/// <summary>
/// DevExpress tablolarının varsayılan İngilizce metinlerini Türkçeleştirir.
/// Listede olmayan metinler DevExpress'in kendi değeriyle görünür.
/// </summary>
public class TurkceGridLocalizer : GridLocalizer
{
    public override string Language => "Türkçe";

    public override string GetLocalizedString(GridStringId id) => id switch
    {
        GridStringId.GridGroupPanelText => "Gruplamak için bir sütun başlığını buraya sürükleyin",
        GridStringId.FindControlFindButton => "Bul",
        GridStringId.FindControlClearButton => "Temizle",
        GridStringId.MenuColumnSortAscending => "Artan Sırala",
        GridStringId.MenuColumnSortDescending => "Azalan Sırala",
        GridStringId.MenuColumnClearSorting => "Sıralamayı Temizle",
        GridStringId.MenuColumnGroup => "Bu Sütuna Göre Grupla",
        GridStringId.MenuColumnUnGroup => "Gruplamayı Kaldır",
        GridStringId.MenuColumnGroupBox => "Gruplama Alanı",
        GridStringId.MenuColumnColumnCustomization => "Sütun Seçici",
        GridStringId.MenuColumnRemoveColumn => "Bu Sütunu Gizle",
        GridStringId.MenuColumnBestFit => "En Uygun Genişlik",
        GridStringId.MenuColumnBestFitAllColumns => "En Uygun Genişlik (Tüm Sütunlar)",
        GridStringId.MenuColumnFilterEditor => "Filtre Düzenleyici...",
        GridStringId.MenuColumnClearFilter => "Filtreyi Temizle",
        GridStringId.MenuColumnFindFilterShow => "Arama Panelini Göster",
        GridStringId.MenuColumnFindFilterHide => "Arama Panelini Gizle",
        GridStringId.MenuColumnAutoFilterRowShow => "Filtre Satırını Göster",
        GridStringId.MenuColumnAutoFilterRowHide => "Filtre Satırını Gizle",
        GridStringId.MenuGroupPanelFullExpand => "Tümünü Aç",
        GridStringId.MenuGroupPanelFullCollapse => "Tümünü Kapat",
        GridStringId.MenuGroupPanelClearGrouping => "Gruplamayı Temizle",
        GridStringId.PopupFilterAll => "(Tümü)",
        GridStringId.PopupFilterCustom => "(Özel)",
        GridStringId.PopupFilterBlanks => "(Boş Olanlar)",
        GridStringId.PopupFilterNonBlanks => "(Dolu Olanlar)",
        GridStringId.CustomizationCaption => "Sütun Seçici",
        _ => base.GetLocalizedString(id)
    };
}

/// <summary>Mesaj kutusu düğmelerini Türkçeleştirir.</summary>
public class TurkceEditorLocalizer : Localizer
{
    public override string Language => "Türkçe";

    public override string GetLocalizedString(StringId id) => id switch
    {
        StringId.XtraMessageBoxOkButtonText => "Tamam",
        StringId.XtraMessageBoxCancelButtonText => "İptal",
        StringId.XtraMessageBoxYesButtonText => "Evet",
        StringId.XtraMessageBoxNoButtonText => "Hayır",
        StringId.XtraMessageBoxRetryButtonText => "Yeniden Dene",
        StringId.XtraMessageBoxIgnoreButtonText => "Yoksay",
        StringId.XtraMessageBoxAbortButtonText => "Durdur",
        StringId.DateEditToday => "Bugün",
        StringId.DateEditClear => "Temizle",
        _ => base.GetLocalizedString(id)
    };
}

public static class TurkceYerellestirme
{
    /// <summary>İlk form açılmadan önce bir kez çağrılır.</summary>
    public static void Etkinlestir()
    {
        GridLocalizer.Active = new TurkceGridLocalizer();
        Localizer.Active = new TurkceEditorLocalizer();
    }
}
