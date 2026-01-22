using API.Contract;
using Microsoft.AspNetCore.Http.Extensions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using System.Net;
using System.Text;

namespace API.CustomMiddelWare
{
    public class ExceptionFormattingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ExceptionFormattingMiddleware> _logger;

        public ExceptionFormattingMiddleware(RequestDelegate next, IWebHostEnvironment env,
            ILoggerFactory loggerFactory)
        {
            _next = next;
            _env = env;
            _logger = loggerFactory
                .CreateLogger<ExceptionFormattingMiddleware>();
        }

        public async Task Invoke(HttpContext httpContext)
        {
            httpContext.Request.EnableBuffering();
            string requestBody = await ReadRequestBody(httpContext.Request);

            // Capture the original response stream.
            var originalBodyStream = httpContext.Response.Body;
            using var responseBody = new MemoryStream();
            httpContext.Response.Body = responseBody;

            httpContext.Response.Body = responseBody;
            try
            {

                await _next(httpContext);
            }
            catch (Exception ex)
            {

                await HandleException(httpContext, ex, _env, requestBody, responseBody);
            }
            responseBody.Seek(0, SeekOrigin.Begin);
            string responseText = await new StreamReader(responseBody).ReadToEndAsync();
            if (httpContext.Response.StatusCode >= 400)
            {
                // Reset the response stream to the beginning to read its content.

                responseText = await new StreamReader(responseBody).ReadToEndAsync();

                _logger.LogError(
                    "Request failed with status code {StatusCode}. \n Request: {@RequestInfo}.\n Request Body: {@RequestBody}.\n Response Body:  {@ResponseBody}",
                    httpContext.Response.StatusCode,
                    GetRequestInfo(httpContext),
                    requestBody,
                    responseText
                );
            }
            if (!string.IsNullOrWhiteSpace(responseText))
            {
                var jObject = JObject.Parse(responseText);

                if (jObject.ContainsKey("isSuccess") && jObject["isSuccess"]?.Type == JTokenType.Boolean && jObject["isSuccess"].Value<bool>() == false)
                {
                    _logger.LogError(
                        "Failed response logged. Status: {StatusCode}.\n Request: {@RequestInfo}.\n Request Body: {@RequestBody}.\n Response Body: {@ResponseBody}",
                        httpContext.Response.StatusCode,
                        GetRequestInfo(httpContext),
                        requestBody,
                        responseText
                    );
                }
            }
            responseBody.Seek(0, SeekOrigin.Begin);

            await responseBody.CopyToAsync(originalBodyStream);
        }

        private async Task HandleException(HttpContext context, Exception exception, IWebHostEnvironment env, string requestBody, MemoryStream responseBody)
        {
            var code = HttpStatusCode.InternalServerError;
            var error = _env.IsDevelopment() ? exception.Message : DummyMessage();
            responseBody.Seek(0, SeekOrigin.Begin);
            string responseText = await new StreamReader(responseBody).ReadToEndAsync();

            _logger.LogError(exception, "An unhandled exception occurred during the request {@RequestInfo}. Body: {@RequestBody}. Response: {@ResponseBody}",
                new
                {
                    context.Request.Method,
                    Url = context.Request.GetDisplayUrl(),
                    context.Request.Headers,
                    QueryString = context.Request.QueryString.Value,
                    IpAddress = context.Connection.RemoteIpAddress?.ToString()
                },
                requestBody,
                responseText
            );
            switch (exception)
            {


            }

            if (code == HttpStatusCode.InternalServerError)
            {
                _logger.LogError(error);
                _logger.LogError(exception.Message);
                _logger.LogError(exception, message:
                    "Http Request Exception Information: {Environment} Schema:{Schema} Host: {Host} Path: {Path} QueryString: {QueryString} Error Message: {ErrorMessage} Error Trace: {StackTrace}",
                    Environment.NewLine, context.Request.Scheme, context.Request.Host, context.Request.Path,
                    context.Request.QueryString, exception.Message, exception.StackTrace);
            }

            var envelope = Envelope.Error(error);
            var result = JsonConvert.SerializeObject(error, new JsonSerializerSettings()
            {
                ContractResolver = new CamelCasePropertyNamesContractResolver()
            });
            context.Response.ContentType = "application/json";
            context.Response.StatusCode = (int)code;
            await context.Response.WriteAsync(result);
        }
        private async Task<string> ReadRequestBody(HttpRequest request)
        {
            try
            {
                // Rewind the stream to the beginning
                request.Body.Seek(0, SeekOrigin.Begin);

                using var reader = new StreamReader(request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
                var body = await reader.ReadToEndAsync();

                // Rewind the stream again so the next middleware can read it
                request.Body.Seek(0, SeekOrigin.Begin);

                return body;
            }
            catch
            {
                return "[Could not read body]";
            }
        }
        private object GetRequestInfo(HttpContext context)
        {
            var headersToRedact = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
               {
                   "Authorization", // Remove the bearer token
                   "Cookie",
                   "x-channel",
                   "x-clientsecret"


               };

            var filteredHeaders = new Dictionary<string, string[]>();
            foreach (var header in context.Request.Headers)
            {
                if (headersToRedact.Contains(header.Key))
                {
                    filteredHeaders[header.Key] = new[] { "[Redacted]" };
                }
                else
                {
                    filteredHeaders[header.Key] = header.Value.ToArray();
                }
            }
            return new
            {
                context.Request.Method,
                Url = context.Request.GetDisplayUrl(),
                Headers = filteredHeaders,
                QueryString = context.Request.QueryString.Value,
                IpAddress = context.Connection.RemoteIpAddress?.ToString()
            };
        }
        private static string DummyMessage()
        {
            return "Something went wrong.Please try again.";
        }
    }
}
