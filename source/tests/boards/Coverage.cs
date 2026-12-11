// Display-path coverage: reads the IL of the patched Assembly-CSharp.dll and checks that every place the game
// shows a board piece, a board thumbnail or a map loading picture goes through the mod, so the new decks, trucks,
// wheels and custom-map pictures are handled wherever the stock ones are.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

static class Coverage
{
    static readonly Dictionary<short, OpCode> Ops = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)).ToDictionary(o => o.Value);

    /// <summary>"Namespace.Type::Method" (nested types as Outer/Inner) of every method, with the "Type::Member" names it calls or reads.</summary>
    public static Dictionary<string, HashSet<string>> CallGraph(string dll)
    {
        var result = new Dictionary<string, HashSet<string>>();
        using (var fs = File.OpenRead(dll))
        using (var pe = new PEReader(fs))
        {
            MetadataReader md = pe.GetMetadataReader();
            foreach (TypeDefinitionHandle th in md.TypeDefinitions)
            {
                TypeDefinition td = md.GetTypeDefinition(th);
                string typeName = TypeName(md, th);
                foreach (MethodDefinitionHandle mh in td.GetMethods())
                {
                    MethodDefinition m = md.GetMethodDefinition(mh);
                    string key = typeName + "::" + md.GetString(m.Name);
                    HashSet<string> calls;
                    if (!result.TryGetValue(key, out calls)) result[key] = calls = new HashSet<string>();
                    if (m.RelativeVirtualAddress == 0) continue;
                    byte[] il = pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes();
                    for (int p = 0; p < il.Length;)
                    {
                        short v = il[p] == 0xFE ? (short)(0xFE00 | il[p + 1]) : il[p];
                        p += il[p] == 0xFE ? 2 : 1;
                        OpCode op;
                        if (!Ops.TryGetValue(v, out op)) break;
                        int size;
                        switch (op.OperandType)
                        {
                            case OperandType.InlineNone: size = 0; break;
                            case OperandType.ShortInlineBrTarget: case OperandType.ShortInlineI: case OperandType.ShortInlineVar: size = 1; break;
                            case OperandType.InlineVar: size = 2; break;
                            case OperandType.InlineI8: case OperandType.InlineR: size = 8; break;
                            case OperandType.InlineSwitch: size = 4 + 4 * BitConverter.ToInt32(il, p); break;
                            default: size = 4; break;
                        }
                        if (op.OperandType == OperandType.InlineMethod || op.OperandType == OperandType.InlineField)
                        {
                            string target = MemberName(md, MetadataTokens.EntityHandle(BitConverter.ToInt32(il, p)));
                            if (target != null) calls.Add(target);
                        }
                        p += size;
                    }
                }
            }
        }
        return result;
    }

    static string TypeName(MetadataReader md, TypeDefinitionHandle h)
    {
        TypeDefinition t = md.GetTypeDefinition(h);
        string n = md.GetString(t.Name);
        TypeDefinitionHandle outer = t.GetDeclaringType();
        if (!outer.IsNil) return TypeName(md, outer) + "/" + n;
        string ns = md.GetString(t.Namespace);
        return ns.Length == 0 ? n : ns + "." + n;
    }

    static string TypeRefName(MetadataReader md, EntityHandle h)
    {
        switch (h.Kind)
        {
            case HandleKind.TypeDefinition: return TypeName(md, (TypeDefinitionHandle)h);
            case HandleKind.TypeReference:
                TypeReference r = md.GetTypeReference((TypeReferenceHandle)h);
                string n = md.GetString(r.Name);
                if (r.ResolutionScope.Kind == HandleKind.TypeReference) return TypeRefName(md, (EntityHandle)r.ResolutionScope) + "/" + n;
                string ns = md.GetString(r.Namespace);
                return ns.Length == 0 ? n : ns + "." + n;
            case HandleKind.TypeSpecification:
                // generic instance: the name of its generic type
                BlobReader b = md.GetBlobReader(md.GetTypeSpecification((TypeSpecificationHandle)h).Signature);
                if (b.ReadSignatureTypeCode() == SignatureTypeCode.GenericTypeInstance) { b.ReadSignatureTypeCode(); return TypeRefName(md, b.ReadTypeHandle()); }
                return "?";
        }
        return "?";
    }

    static string MemberName(MetadataReader md, EntityHandle h)
    {
        switch (h.Kind)
        {
            case HandleKind.MethodDefinition:
                MethodDefinition m = md.GetMethodDefinition((MethodDefinitionHandle)h);
                return TypeName(md, m.GetDeclaringType()) + "::" + md.GetString(m.Name);
            case HandleKind.FieldDefinition:
                FieldDefinition f = md.GetFieldDefinition((FieldDefinitionHandle)h);
                return TypeName(md, f.GetDeclaringType()) + "::" + md.GetString(f.Name);
            case HandleKind.MemberReference:
                MemberReference r = md.GetMemberReference((MemberReferenceHandle)h);
                return TypeRefName(md, r.Parent) + "::" + md.GetString(r.Name);
            case HandleKind.MethodSpecification:
                return MemberName(md, md.GetMethodSpecification((MethodSpecificationHandle)h).Method);
        }
        return null;
    }
}
