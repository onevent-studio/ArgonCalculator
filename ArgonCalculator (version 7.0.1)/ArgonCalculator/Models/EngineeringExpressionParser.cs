using System;
using System.Globalization;

namespace ArgonCalculator.Models;

/// <summary>Evaluates engineering-calculator expressions using invariant decimal notation.</summary>
public sealed class EngineeringExpressionParser
{
    private readonly string _text;
    private readonly bool _degrees;
    private int _position;

    private EngineeringExpressionParser(string text, bool degrees)
    {
        _text = text;
        _degrees = degrees;
    }

    public static double Evaluate(string expression, bool degrees)
    {
        if (string.IsNullOrWhiteSpace(expression))
            throw new FormatException("Введите выражение.");

        var parser = new EngineeringExpressionParser(expression, degrees);
        double result = parser.ParseExpression();
        parser.SkipWhiteSpace();
        if (!parser.AtEnd)
            throw new FormatException("Не удалось разобрать выражение.");
        if (!double.IsFinite(result))
            throw new OverflowException("Результат слишком большой.");
        return result;
    }

    private bool AtEnd => _position >= _text.Length;
    private char Current => AtEnd ? '\0' : _text[_position];

    private double ParseExpression()
    {
        double value = ParseTerm();
        while (true)
        {
            SkipWhiteSpace();
            if (Match('+')) value += ParseTerm();
            else if (Match('-')) value -= ParseTerm();
            else return value;
        }
    }

    private double ParseTerm()
    {
        double value = ParseUnary();
        while (true)
        {
            SkipWhiteSpace();
            if (Match('*'))
            {
                value *= ParseUnary();
            }
            else if (Match('/'))
            {
                double divisor = ParseUnary();
                if (divisor == 0d) throw new DivideByZeroException();
                value /= divisor;
            }
            else if (MatchWord("mod") || Match('%'))
            {
                double divisor = ParseUnary();
                if (divisor == 0d) throw new DivideByZeroException();
                value %= divisor;
            }
            else if (CanStartPrimary(Current))
            {
                // Support calculator-style implicit multiplication (2π, 2(3+4), 2sin(30)).
                value *= ParseUnary();
            }
            else
            {
                return value;
            }
        }
    }

    private double ParseUnary()
    {
        SkipWhiteSpace();
        if (Match('+')) return ParseUnary();
        if (Match('-')) return -ParseUnary();
        return ParsePower();
    }

    private double ParsePower()
    {
        double value = ParsePostfix();
        SkipWhiteSpace();
        if (Match('^'))
            value = Math.Pow(value, ParseUnary());
        return value;
    }

    private double ParsePostfix()
    {
        double value = ParsePrimary();
        while (true)
        {
            SkipWhiteSpace();
            if (!Match('!')) return value;
            value = Factorial(value);
        }
    }

    private double ParsePrimary()
    {
        SkipWhiteSpace();
        if (Match('('))
        {
            double nested = ParseExpression();
            SkipWhiteSpace();
            Require(')');
            return nested;
        }

        if (char.IsDigit(Current) || Current == '.')
            return ParseNumber();

        if (char.IsLetter(Current))
        {
            string identifier = ParseIdentifier().ToLowerInvariant();
            if (identifier == "pi") return Math.PI;
            if (identifier == "e") return Math.E;
            if (identifier == "rand") return Random.Shared.NextDouble();

            SkipWhiteSpace();
            Require('(');
            double argument = ParseExpression();
            SkipWhiteSpace();
            Require(')');
            return ApplyFunction(identifier, argument);
        }

        throw new FormatException("Ожидалось число, функция или открывающая скобка.");
    }

    private double ParseNumber()
    {
        int start = _position;
        bool hasDigits = false;
        while (char.IsDigit(Current))
        {
            hasDigits = true;
            _position++;
        }

        if (Match('.'))
        {
            while (char.IsDigit(Current))
            {
                hasDigits = true;
                _position++;
            }
        }

        if (hasDigits && (Current == 'e' || Current == 'E'))
        {
            int exponentStart = _position++;
            if (Current is '+' or '-') _position++;
            int exponentDigitsStart = _position;
            while (char.IsDigit(Current)) _position++;
            if (exponentDigitsStart == _position) _position = exponentStart;
        }

        if (!hasDigits || !double.TryParse(
                _text[start.._position],
                NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
                CultureInfo.InvariantCulture,
                out double value))
            throw new FormatException("Проверьте введённое число.");

        return value;
    }

    private string ParseIdentifier()
    {
        int start = _position;
        while (char.IsLetter(Current)) _position++;
        return _text[start.._position];
    }

    private double ApplyFunction(string name, double value)
    {
        double angle = _degrees ? value * Math.PI / 180d : value;
        return name switch
        {
            "sin" => Math.Sin(angle),
            "cos" => Math.Cos(angle),
            "tan" => Math.Tan(angle),
            "asin" => FromRadians(Math.Asin(value)),
            "acos" => FromRadians(Math.Acos(value)),
            "atan" => FromRadians(Math.Atan(value)),
            "sinh" => Math.Sinh(value),
            "cosh" => Math.Cosh(value),
            "tanh" => Math.Tanh(value),
            "sqrt" when value >= 0d => Math.Sqrt(value),
            "sqrt" => throw new FormatException("Нельзя извлечь квадратный корень из отрицательного числа."),
            "abs" => Math.Abs(value),
            "exp" => Math.Exp(value),
            "pow10" => Math.Pow(10d, value),
            "ln" when value > 0d => Math.Log(value),
            "ln" => throw new FormatException("Логарифм определён только для положительных чисел."),
            "log" or "log10" when value > 0d => Math.Log10(value),
            "log" or "log10" => throw new FormatException("Логарифм определён только для положительных чисел."),
            "floor" => Math.Floor(value),
            "ceil" => Math.Ceiling(value),
            "round" => Math.Round(value, MidpointRounding.AwayFromZero),
            "dms" => ToDms(value),
            "deg" => ToDecimalDegrees(value),
            _ => throw new FormatException($"Неизвестная функция: {name}.")
        };
    }

    private double FromRadians(double value) => _degrees ? value * 180d / Math.PI : value;

    private static double ToDms(double decimalDegrees)
    {
        double sign = Math.Sign(decimalDegrees);
        double absolute = Math.Abs(decimalDegrees);
        double degrees = Math.Floor(absolute);
        double totalSeconds = Math.Round((absolute - degrees) * 3600d, 2, MidpointRounding.AwayFromZero);

        if (totalSeconds >= 3600d)
        {
            degrees++;
            totalSeconds = 0d;
        }

        double minutes = Math.Floor(totalSeconds / 60d);
        double seconds = totalSeconds - minutes * 60d;
        return sign * (degrees + minutes / 100d + seconds / 10000d);
    }

    private static double ToDecimalDegrees(double packedDms)
    {
        double sign = Math.Sign(packedDms);
        double absolute = Math.Abs(packedDms);
        double degrees = Math.Floor(absolute);
        double minuteAndSecondPart = (absolute - degrees) * 100d;
        double minutes = Math.Floor(minuteAndSecondPart);
        double seconds = (minuteAndSecondPart - minutes) * 100d;

        if (minutes >= 60d || seconds >= 60d)
            throw new FormatException("Для формата DMS минуты и секунды должны быть меньше 60.");

        return sign * (degrees + minutes / 60d + seconds / 3600d);
    }

    private static double Factorial(double value)
    {
        if (value < 0d || value > 170d || value != Math.Truncate(value))
            throw new FormatException("Факториал определён для целых чисел от 0 до 170.");

        double result = 1d;
        for (int i = 2; i <= (int)value; i++) result *= i;
        return result;
    }

    private static bool CanStartPrimary(char character) =>
        char.IsDigit(character) || character == '.' || character == '(' || char.IsLetter(character);

    private bool Match(char character)
    {
        if (Current != character) return false;
        _position++;
        return true;
    }

    private bool MatchWord(string word)
    {
        SkipWhiteSpace();
        if (!_text.AsSpan(_position).StartsWith(word, StringComparison.OrdinalIgnoreCase))
            return false;

        int after = _position + word.Length;
        if (after < _text.Length && char.IsLetter(_text[after]))
            return false;

        _position = after;
        return true;
    }

    private void Require(char character)
    {
        if (!Match(character))
            throw new FormatException($"Ожидался символ «{character}».");
    }

    private void SkipWhiteSpace()
    {
        while (char.IsWhiteSpace(Current)) _position++;
    }
}
