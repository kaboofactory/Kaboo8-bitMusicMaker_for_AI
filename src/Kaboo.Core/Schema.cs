using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Kaboo.Core;

public static class Schema
{
    static readonly JsonNode Root = JsonNode.Parse(typeof(Schema).Assembly.GetManifestResourceStream("schema")!)!;

    public static JsonObject Parse(string json)
    {
        using var doc=JsonDocument.Parse(json,new JsonDocumentOptions { AllowDuplicateProperties=false });
        var node=JsonNode.Parse(doc.RootElement.GetRawText());
        Check(Root,node,"$");
        return node!.AsObject();
    }

    // Implements the subset of JSON Schema used by the embedded v1 contract.
    static void Check(JsonNode rule,JsonNode? value,string path)
    {
        void Fail(string reason) => throw new ArgumentException($"{path}: {reason}");
        if(value==null) throw new ArgumentException($"{path}: null");
        if(rule["oneOf"] is JsonArray choices)
        {
            var option=choices.SingleOrDefault(r=>r!["properties"]!.AsObject()
                .All(k=>k.Value!["const"]==null || value is JsonObject o && JsonNode.DeepEquals(k.Value["const"],o[k.Key])));
            if(option==null) throw new ArgumentException($"{path}: unknown kind/unit");
            Check(option,value,path);
            return;
        }
        if(rule["const"] is JsonNode c && !JsonNode.DeepEquals(value,c)) Fail($"expected {c}");
        if(rule["enum"] is JsonArray options && !options.Any(n=>JsonNode.DeepEquals(value,n))) Fail("invalid enum value");
        switch(rule["type"]?.ToString())
        {
            case "object":
                if(value is not JsonObject obj) throw new ArgumentException($"{path}: expected object");
                foreach(var key in rule["required"]!.AsArray())
                    if(!obj.ContainsKey(key!.ToString())) Fail($"missing {key}");
                foreach(var (name,child) in obj)
                    Check(rule["properties"]![name]??throw new ArgumentException($"{path}.{name}: unknown key"),child,path+"."+name);
                break;
            case "array":
                if(value is not JsonArray arr) throw new ArgumentException($"{path}: expected array");
                if(arr.Count<(int)rule["minItems"]! || arr.Count>(int)rule["maxItems"]!) Fail("invalid count");
                for(int i=0;i<arr.Count;i++) Check(rule["items"]!,arr[i],$"{path}[{i}]");
                break;
            case "string":
                if(value.GetValueKind()!=JsonValueKind.String || value.ToString().Length==0) Fail("expected nonempty string");
                if(rule["pattern"] is JsonNode p && !Regex.IsMatch(value.ToString(),p.ToString().Replace("$",@"\z"))) Fail("invalid format");
                break;
            case "integer":
            case "number":
                if(value.GetValueKind()!=JsonValueKind.Number) Fail("expected number");
                var n=(double)value;
                if(!double.IsFinite(n) || n<(double)rule["minimum"]! || n>(double)rule["maximum"]!) Fail("outside range");
                if(rule["type"]!.ToString()=="integer" && !value.AsValue().TryGetValue<long>(out _)) Fail("expected integer");
                break;
            case "boolean":
                if(value.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False)) Fail("expected boolean");
                break;
        }
    }
}
