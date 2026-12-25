using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Dutchman.Export.Runner
{
    /// <summary>Reads JSON into JObj, JArr, string, double, bool, and null. The exporter itself only writes JSON.</summary>
    public sealed class JsonText
    {
        private const int Deepest = 64;
        private readonly string _text;
        private int _at;

        private JsonText(string text) { _text = text; }

        /// <summary>The value of the text. A text that isn't exactly one JSON value is a FormatException.</summary>
        public static object Read(string text)
        {
            JsonText reader = new JsonText(text ?? "");
            if (reader._text.Length > 0 && reader._text[0] == '\uFEFF') reader._at = 1;
            object value = reader.Value(0);
            reader.Space();
            if (reader._at != reader._text.Length) throw reader.Wrong("more text after the value");
            return value;
        }

        private FormatException Wrong(string why)
        {
            return new FormatException("not valid JSON at letter " + (_at + 1) + ": " + why);
        }

        private void Space()
        {
            while (_at < _text.Length && (_text[_at] == ' ' || _text[_at] == '\t' || _text[_at] == '\r' || _text[_at] == '\n')) _at++;
        }

        private char Next()
        {
            if (_at >= _text.Length) throw Wrong("the text ends too early");
            return _text[_at];
        }

        private void Take(char wanted)
        {
            if (Next() != wanted) throw Wrong("expected " + wanted);
            _at++;
        }

        private object Value(int depth)
        {
            if (depth > Deepest) throw Wrong("nested too deeply");
            Space();
            char c = Next();
            if (c == '{') return Object(depth);
            if (c == '[') return Array(depth);
            if (c == '"') return Text();
            if (c == 't') { Word("true"); return true; }
            if (c == 'f') { Word("false"); return false; }
            if (c == 'n') { Word("null"); return null; }
            return Number();
        }

        private void Word(string word)
        {
            if (string.CompareOrdinal(_text, _at, word, 0, word.Length) != 0) throw Wrong("an unknown word");
            _at += word.Length;
        }

        private JObj Object(int depth)
        {
            JObj found = new JObj();
            Take('{');
            Space();
            if (Next() == '}') { _at++; return found; }
            while (true)
            {
                Space();
                string key = Text();
                if (found.Has(key)) throw Wrong("the key \"" + key + "\" is there twice");
                Space();
                Take(':');
                found.Add(key, Value(depth + 1));
                Space();
                if (Next() == ',') { _at++; continue; }
                Take('}');
                return found;
            }
        }

        private JArr Array(int depth)
        {
            JArr found = new JArr();
            Take('[');
            Space();
            if (Next() == ']') { _at++; return found; }
            while (true)
            {
                found.Add(Value(depth + 1));
                Space();
                if (Next() == ',') { _at++; continue; }
                Take(']');
                return found;
            }
        }

        private string Text()
        {
            Take('"');
            StringBuilder found = new StringBuilder();
            while (true)
            {
                char c = Next();
                _at++;
                if (c == '"') return found.ToString();
                if (c < 0x20) throw Wrong("a line break or control sign inside a text");
                if (c != '\\') { found.Append(c); continue; }
                char e = Next();
                _at++;
                switch (e)
                {
                    case '"': case '\\': case '/': found.Append(e); break;
                    case 'b': found.Append('\b'); break;
                    case 'f': found.Append('\f'); break;
                    case 'n': found.Append('\n'); break;
                    case 'r': found.Append('\r'); break;
                    case 't': found.Append('\t'); break;
                    case 'u':
                        int code;
                        if (_at + 4 > _text.Length || !int.TryParse(_text.Substring(_at, 4), NumberStyles.AllowHexSpecifier,
                                CultureInfo.InvariantCulture, out code)) throw Wrong("\\u needs four hex digits");
                        found.Append((char)code);
                        _at += 4;
                        break;
                    default: throw Wrong("an unknown sign after \\");
                }
            }
        }

        private object Number()
        {
            int start = _at;
            if (_at < _text.Length && _text[_at] == '-') _at++;
            int digits = _at;
            Digits();
            if (_at == digits) throw Wrong("expected a value");
            if (_text[digits] == '0' && _at - digits > 1) throw Wrong("a number starts with 0");
            if (_at < _text.Length && _text[_at] == '.') { _at++; int from = _at; Digits(); if (_at == from) throw Wrong("a digit is missing"); }
            if (_at < _text.Length && (_text[_at] == 'e' || _text[_at] == 'E'))
            {
                _at++;
                if (_at < _text.Length && (_text[_at] == '+' || _text[_at] == '-')) _at++;
                int from = _at;
                Digits();
                if (_at == from) throw Wrong("a digit is missing");
            }
            double value;
            if (!double.TryParse(_text.Substring(start, _at - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || double.IsInfinity(value) || double.IsNaN(value)) throw Wrong("the number is too large");
            return value;
        }

        private void Digits()
        {
            while (_at < _text.Length && _text[_at] >= '0' && _text[_at] <= '9') _at++;
        }
    }
}
