using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using Super.Ui;
using SuperEditor.Fields;
using SuperEditor.Play;
using SuperEditor.Tests.Commands;
using SuperEditor.Tests.Records;

namespace SuperEditor.Tests.Plugins;

/// <summary>The sample project with a file in the place of its field editors, which can be the real ones or ones that can't be used.</summary>
internal static class PluginProject
{
    /// <summary>Where the sample says that its field editors are built.</summary>
    public const string Built = "src/Crypt.Fields/bin/Debug/net10.0/Crypt.Fields.dll";

    /// <summary>The sample's field editors as they were built along with the tests.</summary>
    public static byte[] Sample => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "plugins", "Crypt.Fields.dll"));

    /// <summary>Starts the editor on a record of a copy of the sample.</summary>
    /// <param name="plugin">What's in the file of its field editors, or null for no file.</param>
    /// <param name="before">What to do to the project's files first.</param>
    public static RecordHost Start(string record, byte[]? plugin, Action<TempProject>? before = null)
    {
        var project = CommandProject.Sample();
        if (plugin is not null)
        {
            string file = Path.Combine(project.Root, Built);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, plugin);
        }

        before?.Invoke(project);
        var host = new RecordHost(project, Editor.Start(project.Open(), GamePlay.For(project.Root)));
        host.Widen();
        host.Reveal(record);
        return host;
    }

    /// <summary>What the log says went wrong.</summary>
    public static string[] Problems(this RecordHost host) =>
        [.. host.Run.Service<GamePlay>().Log.Lines.Where(line => line.Problem).Select(line => line.Text)];

    /// <summary>An assembly with nothing in it that refers to these others.</summary>
    public static byte[] Referring(params (string Name, string Version)[] others)
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("Made.dll"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        metadata.AddAssembly(metadata.GetOrAddString("Made"), new Version(1, 0, 0, 0), default, default, default, AssemblyHashAlgorithm.None);
        metadata.AddTypeDefinition(default, default, metadata.GetOrAddString("<Module>"), default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        foreach (var (name, version) in others)
        {
            metadata.AddAssemblyReference(metadata.GetOrAddString(name), Version.Parse(version), default, default, default, default);
        }

        var image = new BlobBuilder();
        new ManagedPEBuilder(PEHeaderBuilder.CreateLibraryHeader(), new MetadataRootBuilder(metadata), new BlobBuilder()).Serialize(image);
        return image.ToArray();
    }

    /// <summary>A plugin that throws this as soon as it's asked for its editors.</summary>
    public static byte[] Throwing(string message) => Made(module => Plugin(module, body => Throw(body, message)));

    /// <summary>
    /// A plugin with one editor, called Failing, for every field that has a unit. It shows nothing for them, and throws
    /// this when it's asked for one thing.
    /// </summary>
    /// <param name="at">The method that throws, such as <c>Beside</c>.</param>
    public static byte[] Failing(string at, string message) => Made(module =>
    {
        var editor = module.DefineType("Failing", TypeAttributes.Public | TypeAttributes.Class, typeof(object), [typeof(IFieldEditor)]);
        Answer(nameof(IFieldEditor.Edits), typeof(bool), typeof(IFieldSchema), body =>
        {
            var unit = body.DeclareLocal(typeof(JsonElement?));
            body.Emit(OpCodes.Ldarg_1);
            body.Emit(OpCodes.Ldstr, "unit");
            body.Emit(OpCodes.Callvirt, typeof(IFieldSchema).GetMethod(nameof(IFieldSchema.Hint))!);
            body.Emit(OpCodes.Stloc, unit);
            body.Emit(OpCodes.Ldloca, unit);
            body.Emit(OpCodes.Call, typeof(JsonElement?).GetProperty(nameof(Nullable<JsonElement>.HasValue))!.GetMethod!);
        });
        Answer(nameof(IFieldEditor.Beside), typeof(UiView), typeof(IField), body =>
        {
            body.Emit(OpCodes.Ldc_R4, 0f);
            body.Emit(OpCodes.Newobj, typeof(Spacer).GetConstructor([typeof(float)])!);
        });
        Answer(nameof(IFieldEditor.Under), typeof(UiView), typeof(IField), body => body.Emit(OpCodes.Ldnull));
        editor.CreateType();

        Plugin(module, body =>
        {
            body.Emit(OpCodes.Ldc_I4_1);
            body.Emit(OpCodes.Newarr, typeof(IFieldEditor));
            body.Emit(OpCodes.Dup);
            body.Emit(OpCodes.Ldc_I4_0);
            body.Emit(OpCodes.Newobj, editor.GetConstructor([])!);
            body.Emit(OpCodes.Stelem_Ref);
        });

        void Answer(string name, Type gives, Type takes, Action<ILGenerator> make) => Method(editor, name, gives, [takes], name == at ? body => Throw(body, message) : make);
    });

    /// <summary>An assembly with what this puts in it.</summary>
    private static byte[] Made(Action<ModuleBuilder> fill)
    {
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("Made"), typeof(object).Assembly);
        fill(assembly.DefineDynamicModule("Made"));
        var file = new MemoryStream();
        assembly.Save(file);
        return file.ToArray();
    }

    /// <summary>The class the editor looks for, which gives its editors with this code.</summary>
    private static void Plugin(ModuleBuilder module, Action<ILGenerator> editors)
    {
        var plugin = module.DefineType("Plugin", TypeAttributes.Public | TypeAttributes.Class, typeof(object), [typeof(IFieldPlugin)]);
        Method(plugin, "get_" + nameof(IFieldPlugin.Editors), typeof(IReadOnlyList<IFieldEditor>), [], editors);
        plugin.CreateType();
    }

    /// <summary>A method that implements one of an interface with this code, which leaves what it gives on the stack or throws.</summary>
    private static void Method(TypeBuilder type, string name, Type gives, Type[] takes, Action<ILGenerator> make)
    {
        var body = type.DefineMethod(name, MethodAttributes.Public | MethodAttributes.Virtual, gives, takes).GetILGenerator();
        make(body);
        body.Emit(OpCodes.Ret);
    }

    private static void Throw(ILGenerator body, string message)
    {
        body.Emit(OpCodes.Ldstr, message);
        body.Emit(OpCodes.Newobj, typeof(InvalidOperationException).GetConstructor([typeof(string)])!);
        body.Emit(OpCodes.Throw);
    }
}
