using System;
using System.Formats.Nrbf;
using System.IO;
using System.Linq;
using System.Text;
using AIO;

if (args.Length < 2 || args.Length > 3 || (args.Length == 3 && args[2] != "--base64"))
{
    Console.Error.WriteLine("Usage: Migration input output [--base64]");
    return 2;
}

try
{
    bool base64 = args.Length == 3;
    using var input = base64
        ? new MemoryStream(Convert.FromBase64String(File.ReadAllText(args[0])))
        : (Stream)File.OpenRead(args[0]);
    var record = NrbfDecoder.Decode(input);
    var converted = record switch
    {
        PrimitiveTypeRecord<string> text => ConvertValue(text.Value),
        PrimitiveTypeRecord<int> number => ConvertValue(number.Value),
        SZArrayRecord<byte> bytes => ConvertValue(bytes.GetArray()),
        SZArrayRecord<int> numbers => ConvertValue(numbers.GetArray()),
        _ => throw new NotSupportedException("This save needs a game-specific data contract mapping.")
    };
    var output = base64 ? Encoding.UTF8.GetBytes(Convert.ToBase64String(converted)) : converted;
    using var file = new FileStream(args[1], FileMode.CreateNew, FileAccess.Write);
    file.Write(output, 0, output.Length);
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static byte[] ConvertValue<T>(T value)
{
    var bytes = AHelper.Binary.Serialize(value);
    var check = AHelper.Binary.Deserialize<T>(bytes);
    bool matches = value is Array a && check is Array b
        ? a.Cast<object>().SequenceEqual(b.Cast<object>())
        : Equals(value, check);
    if (!matches) throw new InvalidDataException("Converted value failed verification.");
    return bytes;
}
