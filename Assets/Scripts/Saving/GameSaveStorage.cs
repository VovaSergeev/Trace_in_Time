using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

internal static class GameSaveStorage
{
    public static JObject Read(string path)
    {
        try
        {
            using var file = File.OpenText(path);
            using var reader = new JsonTextReader(file)
            {
                Culture = CultureInfo.InvariantCulture,
                DateParseHandling = DateParseHandling.None,
                MaxDepth = 32
            };
            var record = JObject.Load(reader, new JsonLoadSettings
            {
                DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
            });
            if (reader.Read())
                throw new InvalidDataException("Unexpected content after the save record.");
            return record;
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    public static int Version(JObject record)
    {
        if (record["version"] is JValue value && value.Type == JTokenType.Integer)
            return value.Value<int>();
        throw new InvalidDataException("Save version is missing or invalid.");
    }

    public static JToken Require(JToken record, string field, JTokenType type)
    {
        var value = record?[field];
        if (value == null || value.Type != type)
            throw new InvalidDataException("Invalid save field: " + field);
        return value;
    }

    public static void CheckMapHeader(JObject record, string signature)
    {
        Require(record, "seed", JTokenType.Integer);
        Require(record, "width", JTokenType.Integer);
        Require(record, "height", JTokenType.Integer);
        Require(record, signature, JTokenType.String);
    }

    public static T Deserialize<T>(JObject record)
    {

        return JsonUtility.FromJson<T>(record.ToString(Formatting.None));
    }

    public static bool IsFinite(Vector3 point) =>
        IsFinite(point.x) && IsFinite(point.y) && IsFinite(point.z);

    public static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    public static void Write(string path, object state, bool preserveBackup)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonUtility.ToJson(state, true));
            if (File.Exists(path))
                File.Replace(temporary, path, preserveBackup ? null : path + ".bak");
            else
                File.Move(temporary, path);
        }
        finally
        {

            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
