using Microsoft.AspNetCore.Mvc;
using SelectPdf;
using System.IO;
namespace API.Controllers
{
    

    [ApiController]
    [Route("api/pdf")]
    public class PdfController : ControllerBase
    {
        private readonly IConfiguration _configuration;

        public PdfController(IConfiguration configuration)
        {
            _configuration = configuration;
        }
        [HttpGet("html-file")]
        public IActionResult HtmlFileToPdf(string fileName)
        {
            // Paths
            string htmlFolderPath = _configuration["StoragePaths:Html"];
            string pdfFolderPath = _configuration["StoragePaths:Pdf"];


            string htmlFilePath = Path.Combine(htmlFolderPath, fileName);

            // Change extension to .pdf
            string pdfFileName = Path.GetFileNameWithoutExtension(fileName) + ".pdf";
            string pdfFilePath = Path.Combine(pdfFolderPath, pdfFileName);

            // Check HTML file exists
            if (!System.IO.File.Exists(htmlFilePath))
            {
                return NotFound("HTML file not found.");
            }

            // Read HTML content
            string htmlContent = System.IO.File.ReadAllText(htmlFilePath);

            // Convert HTML to PDF
            HtmlToPdf converter = new HtmlToPdf();

            // Page settings
            converter.Options.PdfPageSize = PdfPageSize.A4;
            converter.Options.PdfPageOrientation = PdfPageOrientation.Portrait;
            converter.Options.MarginTop = 20;
            converter.Options.MarginBottom = 20;

            PdfDocument doc = converter.ConvertHtmlString(htmlContent);

            // Ensure PDF directory exists
            Directory.CreateDirectory(pdfFolderPath);

            // Save PDF to disk
            doc.Save(pdfFilePath);
            doc.Close();

            return Ok(new
            {
                Message = "PDF generated successfully",
                PdfPath = pdfFilePath
            });
        }
    }

}
