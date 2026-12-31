using System;
using System.Collections.Generic;

namespace TLRPResourceEditor
{
    public class MassImportParser
    {
        public struct MinMax
        {
            public readonly int min;

            public readonly int max;

            public MinMax(int min, int max)
            {
                this.min = min;
                this.max = max;
            }
        }

        private Dictionary<int, MinMax> brEntries = new Dictionary<int, MinMax>();

        private Stack<MinMax> brStack = new Stack<MinMax>(8);

        private int line = 1;

        private int id = -1;

        private int min = -1;

        private int max = -1;

        private int indent;

        private bool neg;

        private bool relativeMax;

        private bool relativeMin;

        private bool entry;

        private bool modifier;

        private int val;

        private int cs;

        private static readonly sbyte[] _massimportparser_actions = new sbyte[60]
        {
            0, 1, 1, 1, 2, 1, 3, 1, 8, 1,
            11, 1, 13, 2, 0, 2, 2, 3, 4, 2,
            3, 5, 2, 3, 6, 2, 3, 7, 2, 9,
            12, 2, 10, 12, 3, 9, 10, 12, 3, 9,
            12, 13, 3, 10, 12, 13, 3, 11, 10, 12,
            4, 9, 10, 12, 13, 4, 11, 10, 12, 13
        };

        private static readonly sbyte[] _massimportparser_key_offsets = new sbyte[37]
        {
            0, 0, 4, 10, 11, 16, 21, 26, 30, 32,
            36, 38, 41, 43, 46, 50, 52, 55, 58, 62,
            67, 71, 73, 77, 79, 82, 84, 87, 91, 93,
            96, 99, 105, 111, 113, 117, 121
        };

        private static readonly char[] _massimportparser_trans_keys = new char[124]
        {
            '\n', '\r', '[', ']', '\t', '\n', '\r', ' ', '[', ']',
            '\n', '\n', '\r', ' ', '[', ']', '\n', '\r', ' ', '[',
            ']', '\n', '\r', ' ', '[', ']', '+', '-', '0', '9',
            '0', '9', ' ', ',', '0', '9', ' ', ',', ' ', '+',
            '-', '0', '9', ']', '0', '9', ' ', ',', '0', '9',
            ' ', ',', ' ', '0', '9', ']', '0', '9', '+', '-',
            '0', '9', ' ', ',', ']', '0', '9', '+', '-', '0',
            '9', '0', '9', ' ', ',', '0', '9', ' ', ',', ' ',
            '+', '-', '0', '9', ']', '0', '9', ' ', ',', '0',
            '9', ' ', ',', ' ', '0', '9', ']', '0', '9', '\t',
            '\n', '\r', ' ', '[', ']', '\t', '\n', '\r', ' ', '[',
            ']', '\n', '\r', '\n', '\r', '[', ']', '\n', '\r', '[',
            ']', '\n', '\r', '\0'
        };

        private static readonly sbyte[] _massimportparser_single_lengths = new sbyte[37]
        {
            0, 4, 6, 1, 5, 5, 5, 2, 0, 2,
            2, 3, 0, 1, 2, 2, 1, 1, 2, 3,
            2, 0, 2, 2, 3, 0, 1, 2, 2, 1,
            1, 6, 6, 2, 4, 4, 2
        };

        private static readonly sbyte[] _massimportparser_range_lengths = new sbyte[37]
        {
            0, 0, 0, 0, 0, 0, 0, 1, 1, 1,
            0, 0, 1, 1, 1, 0, 1, 1, 1, 1,
            1, 1, 1, 0, 0, 1, 1, 1, 0, 1,
            1, 0, 0, 0, 0, 0, 0
        };

        private static readonly byte[] _massimportparser_index_offsets = new byte[37]
        {
            0, 0, 5, 12, 14, 20, 26, 32, 36, 38,
            42, 45, 49, 51, 54, 58, 61, 64, 67, 71,
            76, 80, 82, 86, 89, 93, 95, 98, 102, 105,
            108, 111, 118, 125, 128, 133, 138
        };

        private static readonly sbyte[] _massimportparser_trans_targs = new sbyte[142]
        {
            32, 3, 7, 0, 1, 2, 32, 3, 4, 18,
            0, 1, 32, 0, 32, 3, 5, 7, 0, 1,
            32, 3, 6, 7, 0, 1, 32, 3, 2, 7,
            0, 1, 8, 8, 14, 0, 9, 0, 10, 11,
            9, 0, 10, 11, 0, 11, 12, 12, 0, 13,
            0, 33, 13, 0, 15, 16, 14, 0, 15, 16,
            0, 16, 17, 0, 33, 17, 0, 8, 8, 19,
            0, 15, 16, 34, 19, 0, 21, 21, 27, 0,
            22, 0, 23, 24, 22, 0, 23, 24, 0, 24,
            25, 25, 0, 26, 0, 36, 26, 0, 28, 29,
            27, 0, 28, 29, 0, 29, 30, 0, 36, 30,
            0, 2, 32, 3, 4, 18, 0, 1, 2, 32,
            3, 4, 18, 0, 1, 32, 3, 0, 32, 3,
            20, 0, 35, 32, 3, 20, 0, 35, 32, 3,
            0, 0
        };

        private static readonly sbyte[] _massimportparser_trans_actions = new sbyte[142]
        {
            0, 0, 0, 0, 0, 7, 0, 0, 7, 7,
            0, 7, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 1, 13, 0, 13, 0, 16, 16,
            3, 0, 0, 0, 0, 0, 0, 1, 0, 13,
            0, 19, 3, 0, 22, 22, 3, 0, 0, 0,
            0, 0, 13, 0, 25, 3, 0, 0, 1, 13,
            0, 22, 22, 5, 3, 0, 0, 1, 13, 0,
            13, 0, 16, 16, 3, 0, 0, 0, 0, 0,
            0, 1, 0, 13, 0, 19, 3, 0, 22, 22,
            3, 0, 0, 0, 0, 0, 13, 0, 25, 3,
            0, 0, 0, 0, 0, 0, 0, 0, 11, 11,
            11, 11, 11, 0, 11, 28, 28, 0, 46, 46,
            9, 0, 9, 31, 31, 0, 0, 0, 34, 34,
            0, 0
        };

        private static readonly sbyte[] _massimportparser_eof_actions = new sbyte[37]
        {
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 11, 11, 38, 55, 42, 50
        };

        private const int massimportparser_start = 31;

        private const int massimportparser_first_final = 31;

        private const int massimportparser_error = 0;

        private const int massimportparser_en_main = 31;

        public MassImportParser()
        {
            cs = 31;
        }

        public Dictionary<int, MinMax> Parse(char[] data, int len)
        {
            int num = 0;
            if (num == len)
            {
                goto IL_0439;
            }
            if (cs != 0)
            {
                while (true)
                {
                    sbyte b = _massimportparser_key_offsets[cs];
                    byte b2 = _massimportparser_index_offsets[cs];
                    sbyte b3 = _massimportparser_single_lengths[cs];
                    sbyte b6;
                    if (b3 > 0)
                    {
                        sbyte b4 = b;
                        sbyte b5 = (sbyte)(b + b3 - 1);
                        while (b5 >= b4)
                        {
                            b6 = (sbyte)(b4 + (b5 - b4 >> 1));
                            if (data[num] < _massimportparser_trans_keys[b6])
                            {
                                b5 = (sbyte)(b6 - 1);
                                continue;
                            }
                            if (data[num] > _massimportparser_trans_keys[b6])
                            {
                                b4 = (sbyte)(b6 + 1);
                                continue;
                            }
                            goto IL_0091;
                        }
                        b = (sbyte)(b + b3);
                        b2 = (byte)(b2 + (byte)b3);
                    }
                    b3 = _massimportparser_range_lengths[cs];
                    if (b3 > 0)
                    {
                        sbyte b7 = b;
                        sbyte b8 = (sbyte)(b + (b3 << 1) - 2);
                        while (true)
                        {
                            if (b8 >= b7)
                            {
                                sbyte b9 = (sbyte)(b7 + ((b8 - b7 >> 1) & -2));
                                if (data[num] < _massimportparser_trans_keys[b9])
                                {
                                    b8 = (sbyte)(b9 - 2);
                                    continue;
                                }
                                if (data[num] > _massimportparser_trans_keys[b9 + 1])
                                {
                                    b7 = (sbyte)(b9 + 2);
                                    continue;
                                }
                                b2 = (byte)(b2 + (byte)(b9 - b >> 1));
                                break;
                            }
                            b2 = (byte)(b2 + (byte)b3);
                            break;
                        }
                    }
                    goto IL_012d;
                IL_012d:
                    cs = _massimportparser_trans_targs[b2];
                    if (_massimportparser_trans_actions[b2] != 0)
                    {
                        int num2 = _massimportparser_trans_actions[b2];
                        int num3 = _massimportparser_actions[num2++];
                        while (num3-- > 0)
                        {
                            switch (_massimportparser_actions[num2++])
                            {
                                case 0:
                                    neg = false;
                                    val = 0;
                                    break;
                                case 1:
                                    neg = true;
                                    break;
                                case 2:
                                    val = val * 10 + (data[num] - 48);
                                    break;
                                case 3:
                                    if (neg)
                                    {
                                        val = -1 * val;
                                    }
                                    break;
                                case 4:
                                    min = val;
                                    relativeMin = true;
                                    break;
                                case 5:
                                    max = val;
                                    relativeMax = true;
                                    break;
                                case 6:
                                    min = val;
                                    break;
                                case 7:
                                    max = val;
                                    break;
                                case 8:
                                    indent++;
                                    break;
                                case 9:
                                    modifier = true;
                                    break;
                                case 10:
                                    entry = true;
                                    break;
                                case 11:
                                    id = val;
                                    break;
                                case 12:
                                    {
                                        _ = min;
                                        _ = max;
                                        MinMax minMax = new MinMax(0, 0);
                                        while (indent < brStack.Count)
                                        {
                                            brStack.Pop();
                                        }
                                        if (brStack.Count > 0)
                                        {
                                            minMax = brStack.Peek();
                                        }
                                        if (modifier)
                                        {
                                            if (relativeMin)
                                            {
                                                min += minMax.min;
                                            }
                                            if (relativeMax)
                                            {
                                                max += minMax.max;
                                            }
                                            while (indent >= brStack.Count)
                                            {
                                                brStack.Push(new MinMax(min, max));
                                            }
                                        }
                                        else
                                        {
                                            min = minMax.min;
                                            max = minMax.max;
                                        }
                                        if (entry)
                                        {
                                            if (brEntries.ContainsKey(id))
                                            {
                                                brEntries.Remove(id);
                                            }
                                            brEntries.Add(id, new MinMax(min, max));
                                        }
                                        indent = 0;
                                        id = -1;
                                        min = -1;
                                        max = -1;
                                        relativeMin = false;
                                        relativeMax = false;
                                        entry = false;
                                        modifier = false;
                                        break;
                                    }
                                case 13:
                                    line++;
                                    break;
                            }
                        }
                    }
                    if (cs == 0)
                    {
                        break;
                    }
                    if (++num != len)
                    {
                        continue;
                    }
                    goto IL_0439;
                IL_0091:
                    b2 = (byte)(b2 + (byte)(b6 - b));
                    goto IL_012d;
                }
            }
            goto IL_0641;
        IL_0641:
            if (cs >= 31)
            {
                return brEntries;
            }
            throw new InvalidOperationException("Error Parsing on Line " + line);
        IL_0439:
            if (num == len)
            {
                int num4 = _massimportparser_eof_actions[cs];
                int num5 = _massimportparser_actions[num4++];
                while (num5-- > 0)
                {
                    switch (_massimportparser_actions[num4++])
                    {
                        case 9:
                            modifier = true;
                            break;
                        case 10:
                            entry = true;
                            break;
                        case 11:
                            id = val;
                            break;
                        case 12:
                            {
                                _ = min;
                                _ = max;
                                MinMax minMax2 = new MinMax(0, 0);
                                while (indent < brStack.Count)
                                {
                                    brStack.Pop();
                                }
                                if (brStack.Count > 0)
                                {
                                    minMax2 = brStack.Peek();
                                }
                                if (modifier)
                                {
                                    if (relativeMin)
                                    {
                                        min += minMax2.min;
                                    }
                                    if (relativeMax)
                                    {
                                        max += minMax2.max;
                                    }
                                    while (indent >= brStack.Count)
                                    {
                                        brStack.Push(new MinMax(min, max));
                                    }
                                }
                                else
                                {
                                    min = minMax2.min;
                                    max = minMax2.max;
                                }
                                if (entry)
                                {
                                    if (brEntries.ContainsKey(id))
                                    {
                                        brEntries.Remove(id);
                                    }
                                    brEntries.Add(id, new MinMax(min, max));
                                }
                                indent = 0;
                                id = -1;
                                min = -1;
                                max = -1;
                                relativeMin = false;
                                relativeMax = false;
                                entry = false;
                                modifier = false;
                                break;
                            }
                        case 13:
                            line++;
                            break;
                    }
                }
            }
            goto IL_0641;
        }
    }
}