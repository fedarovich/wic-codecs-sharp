namespace WicCodecsSharp.Interop;

/// <summary>HRESULT values returned by the codecs.</summary>
internal static class HResults
{
    public const int S_OK = 0;
    public const int S_FALSE = 1;

    public const int E_NOTIMPL = unchecked((int)0x80004001);
    public const int E_NOINTERFACE = unchecked((int)0x80004002);
    public const int E_POINTER = unchecked((int)0x80004003);
    public const int E_ABORT = unchecked((int)0x80004004);
    public const int E_FAIL = unchecked((int)0x80004005);
    public const int E_ACCESSDENIED = unchecked((int)0x80070005);
    public const int E_OUTOFMEMORY = unchecked((int)0x8007000E);
    public const int E_INVALIDARG = unchecked((int)0x80070057);
    public const int CLASS_E_NOAGGREGATION = unchecked((int)0x80040110);
    public const int CLASS_E_CLASSNOTAVAILABLE = unchecked((int)0x80040111);
    public const int INTSAFE_E_ARITHMETIC_OVERFLOW = unchecked((int)0x80070216);

    public const int WINCODEC_ERR_WRONGSTATE = unchecked((int)0x88982F04);
    public const int WINCODEC_ERR_VALUEOUTOFRANGE = unchecked((int)0x88982F05);
    public const int WINCODEC_ERR_UNKNOWNIMAGEFORMAT = unchecked((int)0x88982F07);
    public const int WINCODEC_ERR_NOTINITIALIZED = unchecked((int)0x88982F0C);
    public const int WINCODEC_ERR_PROPERTYNOTFOUND = unchecked((int)0x88982F40);
    public const int WINCODEC_ERR_CODECNOTHUMBNAIL = unchecked((int)0x88982F44);
    public const int WINCODEC_ERR_PALETTEUNAVAILABLE = unchecked((int)0x88982F45);
    public const int WINCODEC_ERR_CODECTOOMANYSCANLINES = unchecked((int)0x88982F46);
    public const int WINCODEC_ERR_INTERNALERROR = unchecked((int)0x88982F48);
    public const int WINCODEC_ERR_SOURCERECTDOESNOTMATCHDIMENSIONS = unchecked((int)0x88982F49);
    public const int WINCODEC_ERR_COMPONENTNOTFOUND = unchecked((int)0x88982F50);
    public const int WINCODEC_ERR_IMAGESIZEOUTOFRANGE = unchecked((int)0x88982F51);
    public const int WINCODEC_ERR_TOOMUCHMETADATA = unchecked((int)0x88982F52);
    public const int WINCODEC_ERR_BADIMAGE = unchecked((int)0x88982F60);
    public const int WINCODEC_ERR_BADHEADER = unchecked((int)0x88982F61);
    public const int WINCODEC_ERR_FRAMEMISSING = unchecked((int)0x88982F62);
    public const int WINCODEC_ERR_STREAMWRITE = unchecked((int)0x88982F71);
    public const int WINCODEC_ERR_STREAMREAD = unchecked((int)0x88982F72);
    public const int WINCODEC_ERR_STREAMNOTAVAILABLE = unchecked((int)0x88982F73);
    public const int WINCODEC_ERR_UNSUPPORTEDPIXELFORMAT = unchecked((int)0x88982F80);
    public const int WINCODEC_ERR_UNSUPPORTEDOPERATION = unchecked((int)0x88982F81);
    public const int WINCODEC_ERR_INSUFFICIENTBUFFER = unchecked((int)0x88982F8C);
    public const int WINCODEC_ERR_INVALIDPARAMETER = E_INVALIDARG;
    public const int WINCODEC_ERR_VALUEOVERFLOW = INTSAFE_E_ARITHMETIC_OVERFLOW;
}
