using System.Text.Json;
using SuperEditor.Records;

namespace SuperEditor.Tests.Records;

public class FieldSchemaTests
{
    /// <summary>As the engine writes it, cut down to a few fields.</summary>
    private const string Item = """
        {
          "type": "object",
          "properties": {
            "id": { "type": "string" },
            "chopPower": { "type": "number", "default": 1 },
            "blend": {
              "type": "object",
              "properties": { "normal": { "type": "number" }, "color": { "type": "number" } },
              "additionalProperties": false
            },
            "prices": { "type": "object", "additionalProperties": { "type": "object", "properties": { "coins": { "type": "integer" } } } },
            "$schema": { "type": "string" }
          },
          "required": ["id"],
          "additionalProperties": false,
          "allowComments": true
        }
        """;

    [Fact]
    public void Names_the_fields_in_the_files_order_without_the_schema_key()
    {
        var schema = FieldSchema.Read(Item);

        Assert.Equal(["id", "chopPower", "blend", "prices"], schema.Names);
        Assert.Equal(["normal", "color"], schema.Field("blend")!.Names);
    }

    [Fact]
    public void Requires_only_the_fields_that_are_listed()
    {
        var schema = FieldSchema.Read(Item);

        Assert.True(schema.Requires("id"));
        Assert.False(schema.Requires("chopPower"));
        Assert.False(schema.Requires("nothing"));
    }

    [Fact]
    public void Has_no_schema_for_a_field_that_can_not_be_there()
    {
        var schema = FieldSchema.Read(Item);

        Assert.Null(schema.Field("chopPowr"));
        Assert.Null(schema.Field("id")!.Field("length"));
    }

    [Fact]
    public void Gives_a_dictionarys_values_the_same_schema_under_any_name()
    {
        var prices = FieldSchema.Read(Item).Field("prices")!;

        Assert.Empty(prices.Names);
        Assert.Equal(["coins"], prices.Field("summer")!.Names);
    }

    [Fact]
    public void Prefers_a_field_of_its_own_to_a_dictionarys_value()
    {
        var schema = FieldSchema.Read("""{ "properties": { "a": { "properties": { "own": {} } } }, "additionalProperties": { "properties": { "any": {} } } }""");

        Assert.Equal(["own"], schema.Field("a")!.Names);
        Assert.Equal(["any"], schema.Field("b")!.Names);
    }

    [Fact]
    public void Has_fields_when_it_describes_an_object_or_a_dictionary()
    {
        var schema = FieldSchema.Read(Item);

        Assert.True(schema.HasFields);
        Assert.True(schema.Field("blend")!.HasFields);
        Assert.True(schema.Field("prices")!.HasFields);
        Assert.False(schema.Field("id")!.HasFields);
        Assert.False(FieldSchema.Read("""{ "additionalProperties": false }""").HasFields);
    }

    [Fact]
    public void Follows_a_type_that_holds_itself_as_deep_as_it_is_asked_to()
    {
        var schema = FieldSchema.Read("""{ "properties": { "name": {}, "next": { "$ref": "#", "default": null } }, "required": ["name"] }""");

        for (int depth = 0; depth < 100; depth++)
        {
            schema = schema.Field("next")!;
        }

        Assert.True(schema.HasFields);
        Assert.Equal(["name", "next"], schema.Names);
        Assert.True(schema.Requires("name"));
    }

    [Theory]
    [InlineData("#/properties/children/items")]
    [InlineData("#/properties/a~1b")]
    [InlineData("#/properties/~01")]
    [InlineData("#/properties/two%20words")]
    [InlineData("#/anyOf/1")]
    [InlineData("#/properties/again")]
    public void Finds_what_a_reference_points_at(string reference)
    {
        const string Target = """{ "properties": { "found": {} } }""";
        var schema = FieldSchema.Read($$"""
            {
              "properties": {
                "children": { "items": {{Target}} },
                "a/b": {{Target}},
                "~1": {{Target}},
                "two words": {{Target}},
                "again": { "$ref": "#/properties/children/items" },
                "field": { "$ref": "{{reference}}" }
              },
              "anyOf": [{}, {{Target}}]
            }
            """);

        Assert.Equal(["found"], schema.Field("field")!.Names);
    }

    [Theory]
    [InlineData("\"#/properties/nothing/items\"")]
    [InlineData("\"#/anyOf/1\"")]
    [InlineData("\"#/anyOf/-1\"")]
    [InlineData("\"#/properties/field\"")]
    [InlineData("\"#/properties/back\"")]
    [InlineData("\"other.json\"")]
    [InlineData("\"\"")]
    [InlineData("\"\\ud800\"")]
    [InlineData("7")]
    public void Keeps_what_is_beside_a_reference_that_leads_nowhere_or_in_a_circle(string reference)
    {
        var field = FieldSchema.Read($$"""
            {
              "properties": {
                "field": { "$ref": {{reference}}, "properties": { "beside": {} } },
                "back": { "$ref": "#/properties/field" }
              },
              "anyOf": [{}]
            }
            """).Field("field")!;

        Assert.Equal(["beside"], field.Names);
        Assert.Null(field.Field("nothing"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "properties": ["a"], "additionalProperties": true, "required": "a" }""")]
    [InlineData("""{ "properties": null, "additionalProperties": [], "required": { "a": true } }""")]
    [InlineData("""{ "properties": 1, "required": [1, null, ["a"], "\ud800"] }""")]
    public void Says_nothing_where_the_schema_is_not_as_expected(string json)
    {
        var schema = FieldSchema.Read(json);

        Assert.Empty(schema.Names);
        Assert.False(schema.HasFields);
        Assert.Null(schema.Field("a"));
        Assert.False(schema.Requires("a"));
    }

    [Fact]
    public void Knows_a_field_that_can_be_anything()
    {
        var schema = FieldSchema.Read("""{ "properties": { "any": true, "\ud800": {}, "last": {} } }""");

        Assert.Equal(["any", "last"], schema.Names);
        Assert.False(schema.Field("any")!.HasFields);
        Assert.Null(schema.Field("any")!.Field("a"));
    }

    [Fact]
    public void Reads_comments_and_trailing_commas()
    {
        Assert.Equal(["a"], FieldSchema.Read("""{ "properties": { "a": {}, /* one */ }, }""").Names);
    }

    [Theory]
    [InlineData("", "The schema isn't JSON: ")]
    [InlineData("{ \"properties\": ", "The schema isn't JSON: ")]
    [InlineData("[]", "The schema isn't an object.")]
    [InlineData("true", "The schema isn't an object.")]
    public void Refuses_a_file_that_is_no_schema(string json, string problem)
    {
        var refused = Assert.Throws<JsonException>(() => FieldSchema.Read(json));

        Assert.StartsWith(problem, refused.Message);
        Assert.DoesNotContain("LineNumber", refused.Message);
    }
}
