// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// Uncomment the following #define when adding or modifying tests, or intentionally changing the output of the schema generator.
////#define RECORD

#if RECORD
#warning "Recording mode is enabled. This should never be checked in."
#endif

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DiffPlex;
using DiffPlex.DiffBuilder;
using DiffPlex.DiffBuilder.Model;
using Microsoft;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Schema;

public partial class SchemaTests : MessagePackSerializerTestBase
{
	private const bool RecordMode =
#if RECORD
		true
#else
		false
#endif
		;

	private static readonly string KnownGoodSchemasPath = typeof(SchemaTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "ResourcesPath").Value!;

	private static readonly object RecordingLock = new();

	internal enum Sex
	{
		Male,
		Female,
	}

	[Test, MatrixDataSource]
	public void NullableColorSchema(JsonSchemaDialect dialect)
	{
		JSchema schema = this.AssertSchema(dialect, [new HasNullableColors(null, [null, Color.Empty, Color.FromArgb(0)])]);
		Assert.False(JToken.Parse("""{"Color":true,"Colors":[]}""").IsValid(schema));
	}

	[Test, MatrixDataSource]
	public void BasicObject_Map(JsonSchemaDialect dialect) => this.AssertSchema(dialect, [new BasicObject { IntProperty = 3, StringProperty = "hi" }]);

	[Test, MatrixDataSource]
	public void BasicObject_Map_NamingPolicy(JsonSchemaDialect dialect)
	{
		this.Serializer = this.Serializer with { PropertyNamingPolicy = MessagePackNamingPolicy.CamelCase };
		this.AssertSchema(dialect, [new BasicObject { IntProperty = 3, StringProperty = "hi" }]);
	}

	[Test, MatrixDataSource]
	public void BasicObject_Key_AcceptsNull(JsonSchemaDialect dialect) => this.AssertSchema<ArrayOfValuesObject>(dialect, [null], testName: "BasicObject_Key");

	[Test, MatrixDataSource]
	public void BasicObject_Key_AcceptsArrays(JsonSchemaDialect dialect)
	{
		JSchema schema = this.AssertSchema<ArrayOfValuesObject>(dialect, testName: "BasicObject_Key");

		// Force additional array elements to be denied to verify that the indexes are explicitly allowed by the schema.
		DisallowAdditionalProperties(schema);

		Console.WriteLine("Modified schema:\n{0}", schema.ToString());

		JToken.Parse("""
			["str1", null, true]
			""").Validate(schema);

		JToken.Parse("""
			["str1", { "unknown": "object" }, true]
			""").Validate(schema);
	}

	[Test, MatrixDataSource]
	public void BasicObject_Key_AcceptsMaps(JsonSchemaDialect dialect)
	{
		JSchema schema = this.AssertSchema<ArrayOfValuesObject>(dialect, testName: "BasicObject_Key");

		// Force additional properties to be denied to verify that the indexes are explicitly allowed by the schema.
		DisallowAdditionalProperties(schema);

		JToken.Parse("""
			{
				"0": "str1",
				"2": true
			}
			""").Validate(schema);
	}

	[Test, MatrixDataSource]
	public void BasicObject_Key_Required(JsonSchemaDialect dialect)
	{
		JSchema schema = this.AssertSchema<ArrayOfValuesWithRequired>(dialect);

		// Force additional properties to be denied to verify that the indexes are explicitly allowed by the schema.
		DisallowAdditionalProperties(schema);

		JToken.Parse("""
			{
				"0": "str1",
			}
			""").Validate(schema);
		JToken.Parse("""
			["str1"]
			""").Validate(schema);

		this.LogValidationError(Invalidate(
			JToken.Parse("""
			{
				"1": false,
			}
			"""),
			schema));

		this.LogValidationError(Invalidate(
			JToken.Parse("""
				[]
				"""),
			schema));
	}

	[Test]
	public void Draft2020_12DialectAndDefinitions()
	{
		JsonObject schema = this.Serializer.GetJsonSchema<RecursiveType>();
		string schemaString = schema.ToJsonString();
		Assert.Equal("https://json-schema.org/draft/2020-12/schema", schema["$schema"]?.GetValue<string>());
		Assert.NotNull(schema["$defs"]);
		Assert.Contains("#/$defs/", schemaString);
		Assert.DoesNotContain("definitions", schemaString);
	}

	[Test]
	public void GenericDefinitionsDoNotContainAssemblyQualifiedArguments()
	{
		JsonObject schema = this.Serializer.GetJsonSchema<Family>();
		string schemaString = schema.ToJsonString();
		Assert.DoesNotContain("Version=", schemaString);
		Assert.DoesNotContain("PublicKeyToken", schemaString);
		Assert.Contains(schema["$defs"]!.AsObject().Select(definition => definition.Key), name => name.Contains("System.Collections.Generic.Dictionary`2[System.String,System.Int32]", StringComparison.Ordinal));
	}

	[Test, MatrixDataSource]
	public void Recursive(JsonSchemaDialect dialect) => this.AssertSchema(dialect, [new RecursiveType { Child = new RecursiveType() }]);

	[Test, MatrixDataSource]
	public void Surrogates(JsonSchemaDialect dialect)
	{
		this.AssertSchema<SurrogateTests.OriginalType>(dialect);
	}

	[Test, MatrixDataSource]
	public void Complex(JsonSchemaDialect dialect) => this.AssertSchema(dialect, [
		new Family
		{
			Father = new Person { Name = "Dad", Sex = Sex.Male },
			Mother = new Person { Name = "Mom", Sex = Sex.Female },
			Children = [
				new Person { Name = "Bob", Sex = Sex.Male },
			],
		},
	]);

	[Test, MatrixDataSource]
	public void DateTimeExtension(JsonSchemaDialect dialect) => this.AssertSchema(dialect, [new HasDateTime { Timestamp = DateTime.Now }]);

	[Test, MatrixDataSource]
	public void CustomConverterHasUndocumentedSchema(JsonSchemaDialect dialect) => this.AssertSchema(dialect, [new TypeWithNonDocumentingCustomConverter()]);

	[Test, MatrixDataSource]
	public void CustomConverterWithDocumentedSchema(JsonSchemaDialect dialect)
	{
		this.Serializer = this.Serializer with { Converters = [new DocumentingCustomConverter()] };
		this.AssertSchema(dialect, [new CustomType(), null]);
	}

	[Test, MatrixDataSource]
	public void SubTypeSchema(JsonSchemaDialect dialect) => this.AssertSchema(dialect, [new BaseType { Message = "hi" }, new SubType { Message = "hi", Value = 5 }]);

	/// <summary>
	/// Verify that registering converters while <see cref="MessagePackSerializer.PreserveReferences"/>
	/// is <see langword="true"/> does not mess up the schema generation after it is turned off.
	/// </summary>
	[Test]
	public void ReferencePreservationGraphReset()
	{
		this.Serializer = this.Serializer with
		{
			PreserveReferences = ReferencePreservationMode.RejectCycles,
			Converters = [new DocumentingCustomConverter(), new NonDocumentingCustomConverter()],
		};
		this.Serializer = this.Serializer with { PreserveReferences = ReferencePreservationMode.Off };
		JsonObject schema = this.Serializer.GetJsonSchema<CustomType>();
		string schemaString = schema.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
		Console.WriteLine(schemaString);
		Assert.DoesNotContain("ReferencePreservingConverter", schemaString);
	}

	private static void Record(JsonObject schema, JsonSchemaDialect dialect, string testName)
	{
		string schemaString = SchemaToString(schema);
		string path = GetKnownGoodSchemaPath(dialect, testName);

		// Several tests intentionally share the same snapshot.
		lock (RecordingLock)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(path, schemaString, Encoding.UTF8);
		}
	}

	private static string GetKnownGoodSchemaPath(JsonSchemaDialect dialect, string testName)
	{
		string folder = dialect switch
		{
			JsonSchemaDialect.Draft4 => nameof(JsonSchemaDialect.Draft4),
			JsonSchemaDialect.Draft7 => nameof(JsonSchemaDialect.Draft7),
			JsonSchemaDialect.Draft2020_12 => nameof(JsonSchemaDialect.Draft2020_12),
			_ => throw new ArgumentOutOfRangeException(nameof(dialect), dialect, "Unsupported snapshot dialect."),
		};
		return Path.Combine(KnownGoodSchemasPath, folder, testName + ".schema.json");
	}

	private static void DisallowAdditionalProperties(JSchema schema)
	{
		// We always allow additional properties on types that are explicitly allowed to be anything.
		const JSchemaType All = JSchemaType.Object | JSchemaType.Array | JSchemaType.String | JSchemaType.Integer | JSchemaType.Boolean | JSchemaType.Null | JSchemaType.Number;
		if (schema.Type is JSchemaType type && type != All)
		{
			if (type.HasFlag(JSchemaType.Object) is true)
			{
				schema.AllowAdditionalProperties = false;
			}

			if (type.HasFlag(JSchemaType.Array) is true)
			{
				schema.AllowAdditionalItems = false;
			}
		}

		foreach (JSchema sub in schema.OneOf.Concat(schema.AllOf).Concat(schema.AnyOf).Concat(schema.Items).Concat(schema.Properties.Values))
		{
			DisallowAdditionalProperties(sub);
		}
	}

	private static List<ValidationError> Invalidate(JToken jToken, JSchema schema)
	{
		List<ValidationError> errors = new();
		jToken.Validate(schema, (sender, args) => errors.Add(args.ValidationError));
		Assert.NotEmpty(errors);
		return errors;
	}

	private void LogValidationError(IEnumerable<ValidationError> errors, int indent = 0)
	{
		foreach (ValidationError error in errors)
		{
			Console.WriteLine(new string(' ', indent) + error.Message);
			this.LogValidationError(error.ChildErrors, indent + 2);
		}
	}

	private bool CheckMatchWithLKG(JsonObject schema, JsonSchemaDialect dialect, string testName)
	{
		string actual = SchemaToString(schema);
		string expected = File.ReadAllText(GetKnownGoodSchemaPath(dialect, testName));
		if (expected != actual)
		{
			Console.WriteLine("Schema does not match the known good schema. The diff is shown below with expected as baseline.");

			InlineDiffBuilder inlineBuilder = new(new Differ());
			DiffPaneModel result = inlineBuilder.BuildDiffModel(expected, actual);
			if (result.Lines.Any(l => l.Type != ChangeType.Unchanged))
			{
				int maxLineNumberLength = result.Lines.Count.ToString(CultureInfo.CurrentCulture).Length;
				int lineNumber = 0;
				foreach (DiffPiece? line in result.Lines)
				{
					string lineNumberPrefix = string.Format(CultureInfo.CurrentCulture, "{0," + maxLineNumberLength + "}: ", ++lineNumber);
					string diffPrefix = line.Type switch
					{
						ChangeType.Inserted => "+ ",
						ChangeType.Deleted => "- ",
						_ => "  ",
					};
					Console.WriteLine(lineNumberPrefix + diffPrefix + line.Text);
				}
			}

			return false;
		}

		return true;
	}

	private JSchema AssertSchema<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(JsonSchemaDialect dialect, T?[]? sampleData = null, [CallerMemberName] string? testName = null)
#if NET
		where T : IShapeable<T>
#endif
	{
		Requires.NotNull(testName!);

		JsonObject schema = this.Serializer.GetJsonSchema<T>(new JsonSchemaOptions { Dialect = dialect });
		string schemaString = SchemaToString(schema);

#pragma warning disable CS0162 // Unreachable code detected
		if (RecordMode)
		{
			// Log the schema in the test output and record it.
			Console.WriteLine(schemaString);
			Record(schema, dialect, testName);
		}
		else
		{
			// Verify that the schema matches the LKG copy.
			if (this.CheckMatchWithLKG(schema, dialect, testName))
			{
				Console.WriteLine(schemaString);
			}
			else
			{
				Assert.Fail($"Schema does not match the known good schema for {dialect}.");
			}
		}
#pragma warning restore CS0162 // Unreachable code detected

		// Verify that the schema is valid by parsing it as one.
		JSchema parsedSchema = JSchema.Parse(schemaString);

		// Verify that the sample data actually serializes to the schema.
		if (sampleData is not null)
		{
			int sampleCounter = 0;
			bool anyFailed = false;
			foreach (T? item in sampleData)
			{
				byte[] msgpack = this.Serializer.Serialize(item);
				string json = this.Serializer.ConvertToJson(msgpack);
				Console.WriteLine($"Sample data {++sampleCounter}:");
				var parsed = JsonNode.Parse(json);
				Console.WriteLine(parsed is null ? "null" : parsed.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
				try
				{
					JToken.Parse(json).Validate(parsedSchema);
				}
				catch (Exception ex)
				{
					Console.WriteLine("Failed: {0}", ex);
					anyFailed = true;
				}
			}

			Assert.False(anyFailed);
		}

		return parsedSchema;
	}

	[GenerateShape]
	internal partial class BasicObject
	{
		public BasicObject(int intProperty = 5) => this.IntProperty = intProperty;

		public string? StringProperty { get; set; }

		public int IntProperty { get; set; }
	}

	[GenerateShape]
	internal partial class RecursiveType
	{
		public RecursiveType? Child { get; set; }
	}

	[GenerateShape]
	internal partial class Family
	{
		public Person? Mother { get; set; }

		[Description("The father.")]
		public Person? Father { get; set; }

		[PropertyShape(Name = "progeny")]
		public List<Person> Children { get; set; } = [];
	}

	[Description("A human person.")]
	internal partial class Person
	{
		[Description("The name of the person.")]
		public required string Name { get; set; }

		public Sex Sex { get; set; }

		[DefaultValue(18)]
		public int? Age { get; set; }

		public Dictionary<string, int> PetsAndAges { get; } = [];
	}

	[GenerateShape]
	internal partial class ArrayOfValuesObject
	{
		[Key(0)]
		public string? Property0 { get; set; }

		[Key(2)]
		public bool GappedProperty { get; set; }

		[Key(3)]
		public Person? Person { get; set; }
	}

	[GenerateShape]
	internal partial class ArrayOfValuesWithRequired
	{
		[Key(0)]
		[Description("The first and required property.")]
		public required string? Property0 { get; set; }

		[Key(1)]
		public bool Property1 { get; set; }
	}

	[GenerateShape]
	internal partial class HasDateTime
	{
		public DateTime Timestamp { get; set; }
	}

	[GenerateShape]
	[DerivedTypeShape(typeof(SubType), Tag = 1)]
	internal partial class BaseType
	{
		public string? Message { get; set; }
	}

	[GenerateShape]
	internal partial class SubType : BaseType
	{
		public int Value { get; set; }
	}

	[GenerateShape, MessagePackConverter(typeof(NonDocumentingCustomConverter))]
	internal partial class TypeWithNonDocumentingCustomConverter
	{
	}

	internal partial class NonDocumentingCustomConverter : MessagePackConverter<TypeWithNonDocumentingCustomConverter>
	{
		public override TypeWithNonDocumentingCustomConverter? Read(ref MessagePackReader reader, SerializationContext context)
		{
			if (reader.TryReadNil())
			{
				return null;
			}

			reader.Skip(context);
			return new TypeWithNonDocumentingCustomConverter();
		}

		public override void Write(ref MessagePackWriter writer, in TypeWithNonDocumentingCustomConverter? value, SerializationContext context)
		{
			if (value is null)
			{
				writer.WriteNil();
				return;
			}

			writer.WriteMapHeader(0);
		}
	}

	[GenerateShape]
	internal partial class CustomType
	{
	}

	internal partial class DocumentingCustomConverter : MessagePackConverter<CustomType>
	{
		public override JsonObject GetJsonSchema(JsonSchemaContext context, ITypeShape typeShape)
		{
			return new JsonObject
			{
				["type"] = "object",
				["properties"] = new JsonObject
				{
				},
			};
		}

		public override CustomType? Read(ref MessagePackReader reader, SerializationContext context)
		{
			if (reader.TryReadNil())
			{
				return null;
			}

			reader.Skip(context);
			return new CustomType();
		}

		public override void Write(ref MessagePackWriter writer, in CustomType? value, SerializationContext context)
		{
			if (value is null)
			{
				writer.WriteNil();
				return;
			}

			writer.WriteMapHeader(0);
		}
	}

	[GenerateShape]
	public partial record HasNullableColors(Color? Color, Color?[] Colors);
}
