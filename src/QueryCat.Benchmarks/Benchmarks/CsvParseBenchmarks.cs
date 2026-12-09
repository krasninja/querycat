using System.Globalization;
using BenchmarkDotNet.Attributes;
using nietras.SeparatedValues;
using QueryCat.Backend.Core.Data;
using QueryCat.Backend.Core.Types;
using QueryCat.Backend.Core.Utils;
using QueryCat.Backend.Formatters;
using QueryCat.Backend.Relational;
using QueryCat.Backend.Storage;

namespace QueryCat.Benchmarks.Benchmarks;

[MemoryDiagnoser]
public class CsvParseBenchmarks
{
    [Benchmark]
    public async Task<int> ReadAllUsersWithSep()
    {
        await using var file = UsersCsvFile.OpenTestUsersFile();
        using var csv = await Sep.Reader(_ => new SepReaderOptions
        {
            DisableQuotesParsing = false,
            Unescape = true,
        }).FromAsync(file);

        var rowsFrame = User.ClassBuilder.BuildRowsFrame();
        var row = new Row(rowsFrame);

        while (await csv.MoveNextAsync())
        {
            row[0] = new VariantValue(csv.Current[0].Parse<int>()); // Id.
            row[1] = new VariantValue(csv.Current[1].Parse<string>()); // Email.
            row[2] = new VariantValue(csv.Current[2].Parse<string>()); // FirstName.
            row[3] = new VariantValue(csv.Current[3].Parse<string>()); // LastName.
            row[4] = !csv.Current[4].Span.IsEmpty ? new VariantValue(csv.Current[4].Parse<DateTime>()) : VariantValue.Null; // EmailVerifiedAt.
            row[5] = new VariantValue(csv.Current[5].Parse<string>()); // Address.
            row[6] = new VariantValue(csv.Current[6].Parse<string>()); // State.
            row[7] = new VariantValue(csv.Current[7].Parse<string>()); // Zip.
            row[8] = new VariantValue(csv.Current[8].Parse<string>()); // Phone.
            row[9] = new VariantValue(csv.Current[9].Parse<string>()); // Gender.
            row[10] = new VariantValue(csv.Current[10].Parse<DateTime>()); // DateOfBirth.
            row[11] = new VariantValue(csv.Current[11].Parse<decimal>()); // Balance.
            row[12] = new VariantValue(csv.Current[12].Parse<DateTime>()); // CreatedAt.
            row[13] = !csv.Current[13].Span.IsEmpty ? new VariantValue(csv.Current[13].Parse<string>()) : VariantValue.Null; // RemovedAt.
            row[14] = new VariantValue(csv.Current[14].Parse<string>()); // Phrase.
            rowsFrame.AddRow(row);
        }

        return rowsFrame.TotalRows;
    }

    [Benchmark]
    public async Task<int> ReadAllUsersWithDsvFormatter()
    {
        var fileBlobData = new StreamBlobData(UsersCsvFile.OpenTestUsersFile);
        var input = await new DsvFormatter(',', addFileNameColumn: false).OpenInputAsync(fileBlobData);
        await input.OpenAsync();
        var rowsFrame = new RowsFrame(input.Columns);
        var rowsIterator = input.AsIterable(autoFetch: true);
        await rowsIterator.ToFrameAsync(rowsFrame);
        return rowsFrame.TotalRows;
    }

    [Benchmark]
    public async Task<int> ReadAllUsersWithDelimiterStreamReader()
    {
        var rowsFrame = User.ClassBuilder.BuildRowsFrame();
        var row = new Row(rowsFrame);

        await using var file = UsersCsvFile.OpenTestUsersFile();
        var csv = new DelimiterStreamReader(file, new DelimiterStreamReader.ReaderOptions
        {
            Delimiters = [','],
            QuoteChars = ['"'],
            Culture = CultureInfo.InvariantCulture,
        });

        await csv.ReadAsync();
        while (await csv.ReadAsync())
        {
            row[0] = new VariantValue(csv.GetInt32(0)); // Id.
            row[1] = new VariantValue(csv.GetString(1)); // Email.
            row[2] = new VariantValue(csv.GetString(2)); // FirstName.
            row[3] = new VariantValue(csv.GetString(3)); // LastName.
            var emailVerified = csv.GetField(4);
            row[4] = !emailVerified.IsEmpty ? new VariantValue(DateTime.Parse(emailVerified))
                : VariantValue.Null; // EmailVerifiedAt.
            row[5] = new VariantValue(csv.GetString(5)); // Address.
            row[6] = new VariantValue(csv.GetString(6)); // State.
            row[7] = new VariantValue(csv.GetString(7)); // Zip.
            row[8] = new VariantValue(csv.GetString(8)); // Phone.
            row[9] = new VariantValue(csv.GetString(9)); // Gender.
            row[10] = new VariantValue(csv.GetDateTime(10)); // DateOfBirth.
            row[11] = new VariantValue(csv.GetDecimal(11)); // Balance.
            row[12] = new VariantValue(csv.GetDateTime(12)); // CreatedAt.
            var removedAt = csv.GetField(13);
            row[13] = !removedAt.IsEmpty ? new VariantValue(DateTime.Parse(removedAt))
                : VariantValue.Null; // RemovedAt.
            row[14] = new VariantValue(csv.GetString(14)); // Phrase.
            rowsFrame.AddRow(row);
        }
        return rowsFrame.TotalRows;
    }

    [Benchmark]
    public async Task<int> ReadAllUsersWithSylvanCsv()
    {
        var rowsFrame = User.ClassBuilder.BuildRowsFrame();
        var row = new Row(rowsFrame);

        await using var file = UsersCsvFile.OpenTestUsersFile();
        await using var csv = await Sylvan.Data.Csv.CsvDataReader.CreateAsync(new StreamReader(file), new Sylvan.Data.Csv.CsvDataReaderOptions
        {
            Culture = CultureInfo.InvariantCulture,
            Schema = Sylvan.Data.Csv.CsvSchema.Nullable
        });

        while (await csv.ReadAsync())
        {
            row[0] = new VariantValue(csv.GetInt32(0)); // Id.
            row[1] = new VariantValue(csv.GetString(1)); // Email.
            row[2] = new VariantValue(csv.GetString(2)); // FirstName.
            row[3] = new VariantValue(csv.GetString(3)); // LastName.
            row[4] = !csv.IsDBNull(4) ? new VariantValue(csv.GetDateTime(4)) : VariantValue.Null; // EmailVerifiedAt.
            row[5] = new VariantValue(csv.GetString(5)); // Address.
            row[6] = new VariantValue(csv.GetString(6)); // State.
            row[7] = new VariantValue(csv.GetString(7)); // Zip.
            row[8] = new VariantValue(csv.GetString(8)); // Phone.
            row[9] = new VariantValue(csv.GetString(9)); // Gender.
            row[10] = new VariantValue(csv.GetDateTime(10)); // DateOfBirth.
            row[11] = new VariantValue(csv.GetDecimal(11)); // Balance.
            row[12] = new VariantValue(csv.GetDateTime(12)); // CreatedAt.
            row[13] = !csv.IsDBNull(13) ? new VariantValue(csv.GetDateTime(13)) : VariantValue.Null; // RemovedAt.
            row[14] = new VariantValue(csv.GetString(14)); // Phrase.
            rowsFrame.AddRow(row);
        }

        return rowsFrame.TotalRows;
    }

    [Benchmark]
    public async Task<int> ReadAllUsersWithCsvHelper()
    {
        var rowsFrame = User.ClassBuilder.BuildRowsFrame();
        var row = new Row(rowsFrame);

        await using var file = UsersCsvFile.OpenTestUsersFile();
        await using var csv = CsvHelper.CsvReader.Create(
            new StreamReader(file),
            new CsvHelper.CsvReaderOptions { FormatProvider = CultureInfo.CurrentCulture });
        await csv.ReadAsync();
        await csv.ReadHeaderAsync();

        while (await csv.ReadAsync())
        {
            row[0] = new VariantValue(csv.Parse<int>(0)); // Id.
            row[1] = new VariantValue(csv.GetString(1)); // Email.
            row[2] = new VariantValue(csv.GetString(2)); // FirstName.
            row[3] = new VariantValue(csv.GetString(3)); // LastName.
            var emailVerified = csv.GetString(4);
            row[4] = !string.IsNullOrEmpty(emailVerified) ? new VariantValue(DateTime.Parse(emailVerified))
                : VariantValue.Null; // EmailVerifiedAt.
            row[5] = new VariantValue(csv.GetString(5)); // Address.
            row[6] = new VariantValue(csv.GetString(6)); // State.
            row[7] = new VariantValue(csv.GetString(7)); // Zip.
            row[8] = new VariantValue(csv.GetString(8)); // Phone.
            row[9] = new VariantValue(csv.GetString(9)); // Gender.
            row[10] = new VariantValue(csv.GetString(10)); // DateOfBirth.
            row[11] = new VariantValue(csv.Parse<decimal>(11)); // Balance.
            row[12] = new VariantValue(csv.Parse<DateTime>(12)); // CreatedAt.
            var removedAt = csv.GetString(13);
            row[13] = !string.IsNullOrEmpty(removedAt) ? new VariantValue(DateTime.Parse(removedAt))
                : VariantValue.Null; // RemovedAt.
            row[14] = new VariantValue(csv.GetString(14)); // Phrase.
            rowsFrame.AddRow(row);
        }

        return rowsFrame.TotalRows;
    }

    [Benchmark]
    public int ReadAllUsersWithNRecoCsv()
    {
        var rowsFrame = User.ClassBuilder.BuildRowsFrame();
        var row = new Row(rowsFrame);

        using var file = UsersCsvFile.OpenTestUsersFile();
        var csv = new NReco.Csv.CsvReader(new StreamReader(file));
        csv.Read();

        while (csv.Read())
        {
            row[0] = new VariantValue(int.Parse(csv[0])); // Id.
            row[1] = new VariantValue(csv[1]); // Email.
            row[2] = new VariantValue(csv[2]); // FirstName.
            row[3] = new VariantValue(csv[3]); // LastName.
            var emailVerified = csv[4];
            row[4] = !string.IsNullOrEmpty(emailVerified) ? new VariantValue(DateTime.Parse(emailVerified))
                : VariantValue.Null; // EmailVerifiedAt.
            row[5] = new VariantValue(csv[5]); // Address.
            row[6] = new VariantValue(csv[6]); // State.
            row[7] = new VariantValue(csv[7]); // Zip.
            row[8] = new VariantValue(csv[8]); // Phone.
            row[9] = new VariantValue(csv[9]); // Gender.
            row[10] = new VariantValue(csv[10]); // DateOfBirth.
            row[11] = new VariantValue(decimal.Parse(csv[11])); // Balance.
            row[12] = new VariantValue(DateTime.Parse(csv[12])); // CreatedAt.
            var removedAt = csv[13];
            row[13] = !string.IsNullOrEmpty(removedAt) ? new VariantValue(DateTime.Parse(removedAt))
                : VariantValue.Null; // RemovedAt.
            row[14] = new VariantValue(csv[14]); // Phrase.
            rowsFrame.AddRow(row);
        }

        return rowsFrame.TotalRows;
    }

    [Benchmark]
    public async Task<int> ReadAllUsersWithNaiveStringSplit()
    {
        /*
         * The test is not the correct way of CSV parsing, it is just to test dumb implementation!
         */

        var rowsFrame = User.ClassBuilder.BuildRowsFrame();
        var row = new Row(rowsFrame);

        await using var file = UsersCsvFile.OpenTestUsersFile();
        using var streamReader = new StreamReader(file);
        await streamReader.ReadLineAsync(); // Read header.
        while (await streamReader.ReadLineAsync() is { } line)
        {
            var arr = line.Split(',');
            row[0] = new VariantValue(int.Parse(arr[0])); // Id.
            row[1] = new VariantValue(arr[1]); // Email.
            row[2] = new VariantValue(arr[2]); // FirstName.
            row[3] = new VariantValue(arr[3]); // LastName.
            row[4] = VariantValue.Null; // EmailVerifiedAt.
            row[5] = new VariantValue(arr[5]); // Address.
            row[6] = new VariantValue(arr[6]); // State.
            row[7] = new VariantValue(arr[7]); // Zip.
            row[8] = new VariantValue(arr[8]); // Phone.
            row[9] = new VariantValue(arr[9]); // Gender.
            row[10] = new VariantValue(DateTime.Parse(arr[10])); // DateOfBirth.
            row[11] = new VariantValue(decimal.Parse(arr[11])); // Balance.
            row[12] = new VariantValue(DateTime.Parse(arr[12])); // CreatedAt.
            row[13] = VariantValue.Null; // RemovedAt.
            row[14] = new VariantValue(arr[14]); // Phrase.
            rowsFrame.AddRow(row);
        }

        return rowsFrame.TotalRows;
    }
}
