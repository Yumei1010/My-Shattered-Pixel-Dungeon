using System.Buffers;
using System.Collections.Immutable;
using System.Text;
using System.Text.Json;

namespace MyShatteredPixelDungeon.scripts.world.random;

public static class RandomStateCodec
{
    private const string SchemaVersionProperty = "schemaVersion";
    private const string RootSeedHexProperty = "rootSeedHex";
    private const string FramesProperty = "frames";
    private const string AlgorithmIdProperty = "algorithmId";
    private const string State48HexProperty = "state48Hex";
    private const string AdvanceCountHexProperty = "advanceCountHex";

    private const int SeenSchemaVersion = 1 << 0;
    private const int SeenRootSeedHex = 1 << 1;
    private const int SeenFrames = 1 << 2;
    private const int AllRootProperties = SeenSchemaVersion | SeenRootSeedHex | SeenFrames;

    private const int SeenAlgorithmId = 1 << 0;
    private const int SeenState48Hex = 1 << 1;
    private const int SeenAdvanceCountHex = 1 << 2;
    private const int AllFrameProperties = SeenAlgorithmId | SeenState48Hex | SeenAdvanceCountHex;

    public static string Serialize(RandomStackState state)
    {
        Java48RandomCore.ParseAndValidateSaveStackState(state, nameof(state), out _, out _, out _);

        var buffer = new ArrayBufferWriter<byte>(256);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber(SchemaVersionProperty, state.SchemaVersion);
            writer.WriteString(RootSeedHexProperty, state.RootSeedHex);
            writer.WriteStartArray(FramesProperty);

            var frame = state.Frames[0];
            writer.WriteStartObject();
            writer.WriteString(AlgorithmIdProperty, frame.AlgorithmId);
            writer.WriteString(State48HexProperty, frame.State48Hex);
            writer.WriteString(AdvanceCountHexProperty, frame.AdvanceCountHex);
            writer.WriteEndObject();

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    public static RandomStackState Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        var utf8Bytes = Encoding.UTF8.GetBytes(json);
        RandomStackState candidate;
        try
        {
            candidate = ParseStackStateJson(utf8Bytes);
        }
        catch (JsonException ex) when (ex.GetType() != typeof(JsonException))
        {
            // 将 Utf8JsonReader 内部子类 JsonReaderException 规范为公开 JsonException，保留行列信息与内层异常。
            throw new JsonException(ex.Message, ex.Path, ex.LineNumber, ex.BytePositionInLine, ex);
        }

        Java48RandomCore.ParseAndValidateSaveStackState(candidate, nameof(json), out _, out _, out _);
        return candidate;
    }

    private static RandomStackState ParseStackStateJson(byte[] utf8Bytes)
    {
        var reader = new Utf8JsonReader(
            utf8Bytes,
            new JsonReaderOptions
            {
                CommentHandling = JsonCommentHandling.Disallow,
                AllowTrailingCommas = false
            });

        // 使用底层 Utf8JsonReader 逐词法单元校验，确保重复键、未知键、缺失键与错误 JSON 类型均抛 JsonException。
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("RandomStackState JSON must be a JSON object.");

        var seenRoot = 0;
        var schemaVersion = 0;
        string? rootSeedHex = null;
        ImmutableArray<RandomStreamState> frames = default;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
                break;

            if (reader.TokenType != JsonTokenType.PropertyName)
                throw new JsonException("Expected a JSON property name in RandomStackState object.");

            var propertyName = reader.GetString()
                ?? throw new JsonException("JSON property name cannot be null.");

            switch (propertyName)
            {
                case SchemaVersionProperty:
                    if ((seenRoot & SeenSchemaVersion) != 0)
                        throw new JsonException($"Duplicate JSON property '{SchemaVersionProperty}'.");
                    if (!reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out schemaVersion))
                        throw new JsonException($"JSON property '{SchemaVersionProperty}' must be a 32-bit integer.");
                    seenRoot |= SeenSchemaVersion;
                    break;

                case RootSeedHexProperty:
                    if ((seenRoot & SeenRootSeedHex) != 0)
                        throw new JsonException($"Duplicate JSON property '{RootSeedHexProperty}'.");
                    if (!reader.Read() || reader.TokenType != JsonTokenType.String)
                        throw new JsonException($"JSON property '{RootSeedHexProperty}' must be a JSON string.");
                    rootSeedHex = reader.GetString()!;
                    seenRoot |= SeenRootSeedHex;
                    break;

                case FramesProperty:
                    if ((seenRoot & SeenFrames) != 0)
                        throw new JsonException($"Duplicate JSON property '{FramesProperty}'.");
                    if (!reader.Read() || reader.TokenType != JsonTokenType.StartArray)
                        throw new JsonException($"JSON property '{FramesProperty}' must be a JSON array.");
                    frames = ReadFramesArray(ref reader);
                    seenRoot |= SeenFrames;
                    break;

                default:
                    throw new JsonException($"Unknown JSON property '{propertyName}' in RandomStackState.");
            }
        }

        if (seenRoot != AllRootProperties)
        {
            throw new JsonException(
                $"Missing required JSON property in RandomStackState; required properties are '{SchemaVersionProperty}', '{RootSeedHexProperty}', and '{FramesProperty}'.");
        }

        if (reader.Read())
            throw new JsonException("Unexpected trailing JSON content after RandomStackState object.");

        return new RandomStackState(schemaVersion, rootSeedHex!, frames);
    }

    private static ImmutableArray<RandomStreamState> ReadFramesArray(ref Utf8JsonReader reader)
    {
        var builder = ImmutableArray.CreateBuilder<RandomStreamState>();

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
                return builder.ToImmutable();

            if (reader.TokenType != JsonTokenType.StartObject)
                throw new JsonException("Each element of 'frames' must be a JSON object.");

            builder.Add(ReadFrameObject(ref reader));
        }

        throw new JsonException("Unterminated JSON array for 'frames'.");
    }

    private static RandomStreamState ReadFrameObject(ref Utf8JsonReader reader)
    {
        var seenFrame = 0;
        string? algorithmId = null;
        string? state48Hex = null;
        string? advanceCountHex = null;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                if (seenFrame != AllFrameProperties)
                {
                    throw new JsonException(
                        $"Missing required JSON property in RandomStreamState; required properties are '{AlgorithmIdProperty}', '{State48HexProperty}', and '{AdvanceCountHexProperty}'.");
                }

                return new RandomStreamState(algorithmId!, state48Hex!, advanceCountHex!);
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
                throw new JsonException("Expected a JSON property name in RandomStreamState object.");

            var propertyName = reader.GetString()
                ?? throw new JsonException("JSON property name cannot be null.");

            switch (propertyName)
            {
                case AlgorithmIdProperty:
                    if ((seenFrame & SeenAlgorithmId) != 0)
                        throw new JsonException($"Duplicate JSON property '{AlgorithmIdProperty}' in frame.");
                    if (!reader.Read() || reader.TokenType != JsonTokenType.String)
                        throw new JsonException($"JSON property '{AlgorithmIdProperty}' must be a JSON string.");
                    algorithmId = reader.GetString()!;
                    seenFrame |= SeenAlgorithmId;
                    break;

                case State48HexProperty:
                    if ((seenFrame & SeenState48Hex) != 0)
                        throw new JsonException($"Duplicate JSON property '{State48HexProperty}' in frame.");
                    if (!reader.Read() || reader.TokenType != JsonTokenType.String)
                        throw new JsonException($"JSON property '{State48HexProperty}' must be a JSON string.");
                    state48Hex = reader.GetString()!;
                    seenFrame |= SeenState48Hex;
                    break;

                case AdvanceCountHexProperty:
                    if ((seenFrame & SeenAdvanceCountHex) != 0)
                        throw new JsonException($"Duplicate JSON property '{AdvanceCountHexProperty}' in frame.");
                    if (!reader.Read() || reader.TokenType != JsonTokenType.String)
                        throw new JsonException($"JSON property '{AdvanceCountHexProperty}' must be a JSON string.");
                    advanceCountHex = reader.GetString()!;
                    seenFrame |= SeenAdvanceCountHex;
                    break;

                default:
                    throw new JsonException($"Unknown JSON property '{propertyName}' in RandomStreamState.");
            }
        }

        throw new JsonException("Unterminated JSON object in 'frames'.");
    }
}
