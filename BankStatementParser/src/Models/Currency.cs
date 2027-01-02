using System.ComponentModel;

namespace BankStatementParser.Models;

/// <summary>
/// Supported currencies using ISO 4217 codes where possible.
/// </summary>
public enum Currency
{
    /// <summary>Egyptian Pound (ISO 4217: EGP)</summary>
    [Description("Egyptian Pound")] EGP = 1,

    /// <summary>United States Dollar (ISO 4217: USD)</summary>
    [Description("United States Dollar")] USD = 2,

    /// <summary>British Pound Sterling (ISO 4217: GBP)</summary>
    [Description("British Pound Sterling")] GBP = 3,

    /// <summary>Saudi Riyal (ISO 4217: SAR)</summary>
    [Description("Saudi Riyal")] SAR = 4,

    /// <summary>United Arab Emirates Dirham (ISO 4217: AED)</summary>
    [Description("United Arab Emirates Dirham")] AED = 5,

    /// <summary>Euro (ISO 4217: EUR)</summary>
    [Description("Euro")] EUR = 6,

    /// <summary>Kuwaiti Dinar (ISO 4217: KWD)</summary>
    [Description("Kuwaiti Dinar")] KWD = 7,

    /// <summary>Qatari Riyal (ISO 4217: QAR)</summary>
    [Description("Qatari Riyal")] QAR = 8,

    /// <summary>Bahraini Dinar (ISO 4217: BHD)</summary>
    [Description("Bahraini Dinar")] BHD = 9,

    /// <summary>Omani Rial (ISO 4217: OMR)</summary>
    [Description("Omani Rial")] OMR = 10,

    /// <summary>Jordanian Dinar (ISO 4217: JOD)</summary>
    [Description("Jordanian Dinar")] JOD = 11,

    /// <summary>Swiss Franc (ISO 4217: CHF)</summary>
    [Description("Swiss Franc")] CHF = 12,

    /// <summary>Japanese Yen (ISO 4217: JPY)</summary>
    [Description("Japanese Yen")] JPY = 13,

    /// <summary>Canadian Dollar (ISO 4217: CAD)</summary>
    [Description("Canadian Dollar")] CAD = 14,

    /// <summary>Australian Dollar (ISO 4217: AUD)</summary>
    [Description("Australian Dollar")] AUD = 15,

    /// <summary>Chinese Yuan Renminbi (ISO 4217: CNY)</summary>
    [Description("Chinese Yuan Renminbi")] CNY = 16,

    /// <summary>Turkish Lira (ISO 4217: TRY)</summary>
    [Description("Turkish Lira")] TRY = 17,
}
