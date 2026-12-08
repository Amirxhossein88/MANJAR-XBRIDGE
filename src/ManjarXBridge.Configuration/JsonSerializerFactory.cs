using Newtonsoft.Json;

namespace ManjarXBridge.Configuration
{
    public static class JsonSerializerFactory
    {
        public static JsonSerializerSettings Create()
        {
            return new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                NullValueHandling = NullValueHandling.Include,
                ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver(),
                DateFormatString = "o"
            };
        }
    }
}
