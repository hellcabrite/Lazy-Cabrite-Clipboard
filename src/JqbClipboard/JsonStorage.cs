using System;
using System.Web.Script.Serialization;

namespace JqbClipboard.Core
{
    /// <summary>基于 .NET 内置 JavaScriptSerializer 的轻量 JSON 持久化。</summary>
    public static class JsonStorage
    {
        private static readonly JavaScriptSerializer Serializer = CreateSerializer();

        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            serializer.RecursionLimit = 64;
            return serializer;
        }

        public static string Serialize(object value)
        {
            if (value == null)
            {
                return "null";
            }
            return Serializer.Serialize(value);
        }

        public static T Deserialize<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }
            return Serializer.Deserialize<T>(json);
        }
    }
}
