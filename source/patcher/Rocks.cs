// Minimal stand-in for Mono.Cecil.Rocks (SimplifyMacros / OptimizeMacros), same behaviour as Cecil 0.11's MethodBodyRocks.
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Mono.Cecil.Rocks
{
    public static class MethodBodyRocks
    {
        static ParameterDefinition GetParameter(MethodBody self, int index)
        {
            var method = self.Method;
            if (method.HasThis) { if (index == 0) return self.ThisParameter; index--; }
            return method.Parameters[index];
        }

        static void Expand(Instruction i, OpCode op, object operand) { i.OpCode = op; i.Operand = operand; }
        static void Make(Instruction i, OpCode op) { i.OpCode = op; i.Operand = null; }

        public static void SimplifyMacros(this MethodBody self)
        {
            foreach (var i in self.Instructions)
            {
                if (i.OpCode.OpCodeType != OpCodeType.Macro) continue;
                switch (i.OpCode.Code)
                {
                    case Code.Ldarg_0: Expand(i, OpCodes.Ldarg, GetParameter(self, 0)); break;
                    case Code.Ldarg_1: Expand(i, OpCodes.Ldarg, GetParameter(self, 1)); break;
                    case Code.Ldarg_2: Expand(i, OpCodes.Ldarg, GetParameter(self, 2)); break;
                    case Code.Ldarg_3: Expand(i, OpCodes.Ldarg, GetParameter(self, 3)); break;
                    case Code.Ldloc_0: Expand(i, OpCodes.Ldloc, self.Variables[0]); break;
                    case Code.Ldloc_1: Expand(i, OpCodes.Ldloc, self.Variables[1]); break;
                    case Code.Ldloc_2: Expand(i, OpCodes.Ldloc, self.Variables[2]); break;
                    case Code.Ldloc_3: Expand(i, OpCodes.Ldloc, self.Variables[3]); break;
                    case Code.Stloc_0: Expand(i, OpCodes.Stloc, self.Variables[0]); break;
                    case Code.Stloc_1: Expand(i, OpCodes.Stloc, self.Variables[1]); break;
                    case Code.Stloc_2: Expand(i, OpCodes.Stloc, self.Variables[2]); break;
                    case Code.Stloc_3: Expand(i, OpCodes.Stloc, self.Variables[3]); break;
                    case Code.Ldarg_S: i.OpCode = OpCodes.Ldarg; break;
                    case Code.Ldarga_S: i.OpCode = OpCodes.Ldarga; break;
                    case Code.Starg_S: i.OpCode = OpCodes.Starg; break;
                    case Code.Ldloc_S: i.OpCode = OpCodes.Ldloc; break;
                    case Code.Ldloca_S: i.OpCode = OpCodes.Ldloca; break;
                    case Code.Stloc_S: i.OpCode = OpCodes.Stloc; break;
                    case Code.Ldc_I4_M1: Expand(i, OpCodes.Ldc_I4, -1); break;
                    case Code.Ldc_I4_0: Expand(i, OpCodes.Ldc_I4, 0); break;
                    case Code.Ldc_I4_1: Expand(i, OpCodes.Ldc_I4, 1); break;
                    case Code.Ldc_I4_2: Expand(i, OpCodes.Ldc_I4, 2); break;
                    case Code.Ldc_I4_3: Expand(i, OpCodes.Ldc_I4, 3); break;
                    case Code.Ldc_I4_4: Expand(i, OpCodes.Ldc_I4, 4); break;
                    case Code.Ldc_I4_5: Expand(i, OpCodes.Ldc_I4, 5); break;
                    case Code.Ldc_I4_6: Expand(i, OpCodes.Ldc_I4, 6); break;
                    case Code.Ldc_I4_7: Expand(i, OpCodes.Ldc_I4, 7); break;
                    case Code.Ldc_I4_8: Expand(i, OpCodes.Ldc_I4, 8); break;
                    case Code.Ldc_I4_S: Expand(i, OpCodes.Ldc_I4, (int)(sbyte)i.Operand); break;
                    case Code.Br_S: i.OpCode = OpCodes.Br; break;
                    case Code.Brfalse_S: i.OpCode = OpCodes.Brfalse; break;
                    case Code.Brtrue_S: i.OpCode = OpCodes.Brtrue; break;
                    case Code.Beq_S: i.OpCode = OpCodes.Beq; break;
                    case Code.Bge_S: i.OpCode = OpCodes.Bge; break;
                    case Code.Bgt_S: i.OpCode = OpCodes.Bgt; break;
                    case Code.Ble_S: i.OpCode = OpCodes.Ble; break;
                    case Code.Blt_S: i.OpCode = OpCodes.Blt; break;
                    case Code.Bne_Un_S: i.OpCode = OpCodes.Bne_Un; break;
                    case Code.Bge_Un_S: i.OpCode = OpCodes.Bge_Un; break;
                    case Code.Bgt_Un_S: i.OpCode = OpCodes.Bgt_Un; break;
                    case Code.Ble_Un_S: i.OpCode = OpCodes.Ble_Un; break;
                    case Code.Blt_Un_S: i.OpCode = OpCodes.Blt_Un; break;
                    case Code.Leave_S: i.OpCode = OpCodes.Leave; break;
                }
            }
        }

        public static void OptimizeMacros(this MethodBody self)
        {
            var method = self.Method;
            foreach (var i in self.Instructions)
            {
                int index;
                switch (i.OpCode.Code)
                {
                    case Code.Ldarg:
                        index = ((ParameterDefinition)i.Operand).Index;
                        if (index == -1 && i.Operand == self.ThisParameter) index = 0;
                        else if (method.HasThis) index++;
                        switch (index)
                        {
                            case 0: Make(i, OpCodes.Ldarg_0); break;
                            case 1: Make(i, OpCodes.Ldarg_1); break;
                            case 2: Make(i, OpCodes.Ldarg_2); break;
                            case 3: Make(i, OpCodes.Ldarg_3); break;
                            default: if (index < 256) Expand(i, OpCodes.Ldarg_S, i.Operand); break;
                        }
                        break;
                    case Code.Ldloc:
                        index = ((VariableDefinition)i.Operand).Index;
                        switch (index)
                        {
                            case 0: Make(i, OpCodes.Ldloc_0); break;
                            case 1: Make(i, OpCodes.Ldloc_1); break;
                            case 2: Make(i, OpCodes.Ldloc_2); break;
                            case 3: Make(i, OpCodes.Ldloc_3); break;
                            default: if (index < 256) Expand(i, OpCodes.Ldloc_S, i.Operand); break;
                        }
                        break;
                    case Code.Stloc:
                        index = ((VariableDefinition)i.Operand).Index;
                        switch (index)
                        {
                            case 0: Make(i, OpCodes.Stloc_0); break;
                            case 1: Make(i, OpCodes.Stloc_1); break;
                            case 2: Make(i, OpCodes.Stloc_2); break;
                            case 3: Make(i, OpCodes.Stloc_3); break;
                            default: if (index < 256) Expand(i, OpCodes.Stloc_S, i.Operand); break;
                        }
                        break;
                    case Code.Ldarga:
                        index = ((ParameterDefinition)i.Operand).Index;
                        if (index == -1 && i.Operand == self.ThisParameter) index = 0;
                        else if (method.HasThis) index++;
                        if (index < 256) Expand(i, OpCodes.Ldarga_S, i.Operand);
                        break;
                    case Code.Ldloca:
                        if (((VariableDefinition)i.Operand).Index < 256) Expand(i, OpCodes.Ldloca_S, i.Operand);
                        break;
                    case Code.Ldc_I4:
                        int v = (int)i.Operand;
                        switch (v)
                        {
                            case -1: Make(i, OpCodes.Ldc_I4_M1); break;
                            case 0: Make(i, OpCodes.Ldc_I4_0); break;
                            case 1: Make(i, OpCodes.Ldc_I4_1); break;
                            case 2: Make(i, OpCodes.Ldc_I4_2); break;
                            case 3: Make(i, OpCodes.Ldc_I4_3); break;
                            case 4: Make(i, OpCodes.Ldc_I4_4); break;
                            case 5: Make(i, OpCodes.Ldc_I4_5); break;
                            case 6: Make(i, OpCodes.Ldc_I4_6); break;
                            case 7: Make(i, OpCodes.Ldc_I4_7); break;
                            case 8: Make(i, OpCodes.Ldc_I4_8); break;
                            default: if (v >= -128 && v < 128) Expand(i, OpCodes.Ldc_I4_S, (sbyte)v); break;
                        }
                        break;
                }
            }
            OptimizeBranches(self);
        }

        static void OptimizeBranches(MethodBody body)
        {
            ComputeOffsets(body);
            foreach (var i in body.Instructions)
            {
                if (i.OpCode.OperandType != OperandType.InlineBrTarget) continue;
                if (OptimizeBranch(i)) ComputeOffsets(body);
            }
        }

        static bool OptimizeBranch(Instruction i)
        {
            var offset = ((Instruction)i.Operand).Offset - (i.Offset + i.OpCode.Size + 4);
            if (!(offset >= -128 && offset <= 127)) return false;
            switch (i.OpCode.Code)
            {
                case Code.Br: i.OpCode = OpCodes.Br_S; break;
                case Code.Brfalse: i.OpCode = OpCodes.Brfalse_S; break;
                case Code.Brtrue: i.OpCode = OpCodes.Brtrue_S; break;
                case Code.Beq: i.OpCode = OpCodes.Beq_S; break;
                case Code.Bge: i.OpCode = OpCodes.Bge_S; break;
                case Code.Bgt: i.OpCode = OpCodes.Bgt_S; break;
                case Code.Ble: i.OpCode = OpCodes.Ble_S; break;
                case Code.Blt: i.OpCode = OpCodes.Blt_S; break;
                case Code.Bne_Un: i.OpCode = OpCodes.Bne_Un_S; break;
                case Code.Bge_Un: i.OpCode = OpCodes.Bge_Un_S; break;
                case Code.Bgt_Un: i.OpCode = OpCodes.Bgt_Un_S; break;
                case Code.Ble_Un: i.OpCode = OpCodes.Ble_Un_S; break;
                case Code.Blt_Un: i.OpCode = OpCodes.Blt_Un_S; break;
                case Code.Leave: i.OpCode = OpCodes.Leave_S; break;
            }
            return true;
        }

        static void ComputeOffsets(MethodBody body)
        {
            int offset = 0;
            foreach (var i in body.Instructions) { i.Offset = offset; offset += i.GetSize(); }
        }
    }
}
