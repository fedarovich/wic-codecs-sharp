namespace WicCodecsSharp.Interop;

/// <summary>Well-known GUIDs of the Windows Imaging Component.</summary>
internal static class WicGuids
{
    public static readonly Guid IID_IUnknown = new("00000000-0000-0000-C000-000000000046");
    public static readonly Guid IID_IClassFactory = new("00000001-0000-0000-C000-000000000046");
    public static readonly Guid IID_IEnumUnknown = new("00000100-0000-0000-C000-000000000046");
    public static readonly Guid IID_IStream = new("0000000C-0000-0000-C000-000000000046");

    public static readonly Guid IID_IWICBitmapSource = new("00000120-a8f2-4877-ba0a-fd2b6645fb94");
    public static readonly Guid IID_IWICBitmap = new("00000121-a8f2-4877-ba0a-fd2b6645fb94");
    public static readonly Guid IID_IWICBitmapFrameDecode = new("3B16811B-6A43-4ec9-A813-3D930C13B940");
    public static readonly Guid IID_IWICBitmapDecoder = new("9EDDE9E7-8DEE-47ea-99DF-E6FAF2ED44BF");
    public static readonly Guid IID_IWICBitmapSourceTransform = new("3B16811B-6A43-4ec9-B713-3D5A0C13B940");
    public static readonly Guid IID_IWICBitmapEncoder = new("00000103-a8f2-4877-ba0a-fd2b6645fb94");
    public static readonly Guid IID_IWICBitmapFrameEncode = new("00000105-a8f2-4877-ba0a-fd2b6645fb94");
    public static readonly Guid IID_IWICMetadataBlockReader = new("FEAA2A8D-B3F3-43E4-B25C-D1DE990A1AE1");
    public static readonly Guid IID_IWICBitmapDecoderInfo = new("D8CD007F-D08F-4191-9BFC-236EA7F0E4B5");
    public static readonly Guid IID_IWICBitmapEncoderInfo = new("94C9B4EE-A09F-4f92-8A1E-4A9BCE7E76FB");
    public static readonly Guid IID_IWICComponentFactory = new("412D0C3A-9650-44FA-AF5B-DD2A06C8E8FB");

    public static readonly Guid CLSID_WICImagingFactory = new("cacaf262-9370-4615-a13b-9f5539da4c0a");
    public static readonly Guid CATID_WICBitmapDecoders = new("7ED96837-96F0-4812-B211-F13C24117ED3");
    public static readonly Guid CATID_WICBitmapEncoders = new("AC757296-3522-4E11-9862-C17BE5A1767E");

    public static readonly Guid ContainerFormatBmp = new("0af1d87e-fcfe-4188-bdeb-a7906471cbe3");
    public static readonly Guid ContainerFormatPng = new("1b7cfaf4-713f-473c-bbcd-6137425faeaf");
    public static readonly Guid ContainerFormatIco = new("a3a860c4-338f-4c17-919a-fba4b5628f21");
    public static readonly Guid ContainerFormatJpeg = new("19e4a5aa-5662-4fc5-a0c0-1758028e1057");
    public static readonly Guid ContainerFormatTiff = new("163bcc30-e2e9-4f0b-961d-a3e9fdb788a3");
    public static readonly Guid ContainerFormatGif = new("1f8a5601-7d4d-4cbd-9c82-1bc8d4eeb9a5");
    public static readonly Guid ContainerFormatDds = new("9967cb95-2e85-4ac8-8ca2-83d7ccd425c9");
    public static readonly Guid ContainerFormatAdng = new("f3ff6d0d-38c0-41c4-b1fe-1f3824f17b84");
    public static readonly Guid ContainerFormatHeif = new("e1e62521-6787-405b-a339-500715b5763f");
    public static readonly Guid ContainerFormatWebp = new("e094b0e2-67f2-45b3-b0ea-115337ca7cf3");
    public static readonly Guid ContainerFormatJpegXL = new("fec14e3f-427a-4736-aae6-27ed84f69322");

    public static readonly Guid PixelFormatDontCare = new("6fddc324-4e03-4bfe-b185-3d77768dc900");
    public static readonly Guid PixelFormat1bppIndexed = new("6fddc324-4e03-4bfe-b185-3d77768dc901");
    public static readonly Guid PixelFormat2bppIndexed = new("6fddc324-4e03-4bfe-b185-3d77768dc902");
    public static readonly Guid PixelFormat4bppIndexed = new("6fddc324-4e03-4bfe-b185-3d77768dc903");
    public static readonly Guid PixelFormat8bppIndexed = new("6fddc324-4e03-4bfe-b185-3d77768dc904");
    public static readonly Guid PixelFormatBlackWhite = new("6fddc324-4e03-4bfe-b185-3d77768dc905");
    public static readonly Guid PixelFormat8bppGray = new("6fddc324-4e03-4bfe-b185-3d77768dc908");
    public static readonly Guid PixelFormat16bppGray = new("6fddc324-4e03-4bfe-b185-3d77768dc90b");
    public static readonly Guid PixelFormat24bppBGR = new("6fddc324-4e03-4bfe-b185-3d77768dc90c");
    public static readonly Guid PixelFormat24bppRGB = new("6fddc324-4e03-4bfe-b185-3d77768dc90d");
    public static readonly Guid PixelFormat32bppBGR = new("6fddc324-4e03-4bfe-b185-3d77768dc90e");
    public static readonly Guid PixelFormat32bppBGRA = new("6fddc324-4e03-4bfe-b185-3d77768dc90f");
    public static readonly Guid PixelFormat32bppPBGRA = new("6fddc324-4e03-4bfe-b185-3d77768dc910");
    public static readonly Guid PixelFormat32bppGrayFloat = new("6fddc324-4e03-4bfe-b185-3d77768dc911");
    public static readonly Guid PixelFormat32bppRGBA = new("f5c7ad2d-6a8d-43dd-a7a8-a29935261ae9");
    public static readonly Guid PixelFormat32bppPRGBA = new("3cc4a650-a527-4d37-a916-3142c7ebedba");
    public static readonly Guid PixelFormat48bppRGB = new("6fddc324-4e03-4bfe-b185-3d77768dc915");
    public static readonly Guid PixelFormat48bppBGR = new("e605a384-b468-46ce-bb2e-36f180e64313");
    public static readonly Guid PixelFormat64bppRGBA = new("6fddc324-4e03-4bfe-b185-3d77768dc916");
    public static readonly Guid PixelFormat64bppBGRA = new("1562ff7c-d352-46f9-979e-42976b792246");
    public static readonly Guid PixelFormat64bppPRGBA = new("6fddc324-4e03-4bfe-b185-3d77768dc917");
    public static readonly Guid PixelFormat128bppRGBAFloat = new("6fddc324-4e03-4bfe-b185-3d77768dc919");
    public static readonly Guid PixelFormat128bppPRGBAFloat = new("6fddc324-4e03-4bfe-b185-3d77768dc91a");
    public static readonly Guid PixelFormat128bppRGBFloat = new("6fddc324-4e03-4bfe-b185-3d77768dc91b");
    public static readonly Guid PixelFormat32bppCMYK = new("6fddc324-4e03-4bfe-b185-3d77768dc91c");
    public static readonly Guid PixelFormat64bppCMYK = new("6fddc324-4e03-4bfe-b185-3d77768dc91f");
    public static readonly Guid PixelFormat64bppRGBAHalf = new("6fddc324-4e03-4bfe-b185-3d77768dc93a");
    public static readonly Guid PixelFormat48bppRGBHalf = new("6fddc324-4e03-4bfe-b185-3d77768dc93b");

    public static readonly Guid MetadataFormatIfd = new("537396C6-2D8A-4BB6-9BF8-2F0A8E2A3ADF");
    public static readonly Guid MetadataFormatXmp = new("BB5ACC38-F216-4CEC-A6C5-5F6E739763A9");
}
