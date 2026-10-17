using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Storage.Streams;

namespace LumeDrive
{
    public sealed class PdfPreview : IDisposable
    {
        private InMemoryRandomAccessStream input;
        private PdfDocument document;
        public uint PageCount {get{return document.PageCount;}}
        public async Task Open(string path)
        {
            input=new InMemoryRandomAccessStream();
            using(var file=File.OpenRead(path)){if(file.Length>32L*1024*1024)throw new InvalidDataException("Pré-visualização de PDF limitada a 32 MiB.");var writer=input.AsStreamForWrite();await file.CopyToAsync(writer);await writer.FlushAsync();}
            input.Seek(0);document=await PdfDocument.LoadFromStreamAsync(input);
        }
        public async Task<BitmapSource> Render(uint index)
        {
            using(var page=document.GetPage(index))
            using(var output=new InMemoryRandomAccessStream())
            {
                double scale=Math.Min(1.5,1600.0/Math.Max(page.Size.Width,page.Size.Height));
                await page.RenderToStreamAsync(output,new PdfPageRenderOptions{DestinationWidth=(uint)Math.Max(1,page.Size.Width*scale),DestinationHeight=(uint)Math.Max(1,page.Size.Height*scale)});
                output.Seek(0);var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=output.AsStreamForRead();image.EndInit();image.Freeze();return image;
            }
        }
        public void Dispose(){document=null;if(input!=null){input.Dispose();input=null;}}
    }
}
