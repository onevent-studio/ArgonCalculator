using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Input;
using ArgonCalculator.Models;

namespace ArgonCalculator.ViewModels;

public sealed class MainWindowViewModel : ViewModelBase
{
    private const string DefaultCalculation = "0";
    private static readonly string HistoryFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "OnEvent Studio", "ArgonCalculator", "history.json");

    private string _calculations = DefaultCalculation;
    private bool _isShowingError;
    private bool _isResultDisplayed;
    private bool _isEngineeringMode;
    private bool _isDegreeMode = true;
    private bool _isScientificNotation;
    private bool _isSecondFunctionMode;
    private bool _isHistoryOpen;
    private double _lastEngineeringResult;

    public string Calculations
    {
        get => _calculations;
        private set
        {
            if (_calculations == value) return;
            _calculations = value;
            OnPropertyChanged();
        }
    }

    public bool IsEngineeringMode
    {
        get => _isEngineeringMode;
        private set
        {
            if (_isEngineeringMode == value) return;
            _isEngineeringMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ModeToggleText));
            OnPropertyChanged(nameof(IsStandardMode));
        }
    }

    public bool IsStandardMode => !IsEngineeringMode;
    public string ModeToggleText => IsEngineeringMode ? "Обычный" : "Инженерный";
    public string AngleUnitLabel => _isDegreeMode ? "DEG" : "RAD";
    public string SecondFunctionLabel => _isSecondFunctionMode ? "1st" : "2nd";

    public bool IsHistoryOpen
    {
        get => _isHistoryOpen;
        private set
        {
            if (_isHistoryOpen == value) return;
            _isHistoryOpen = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<CalculationHistoryItem> HistoryItems { get; } = new();
    public bool HasHistory => HistoryItems.Count > 0;
    public bool IsHistoryEmpty => !HasHistory;

    public ICommand NumberCommand { get; }
    public ICommand ChangeSymbolCommand { get; }
    public ICommand ClearAllCommand { get; }
    public ICommand ClearCommand { get; }
    public ICommand AdditionCommand { get; }
    public ICommand SubtractionCommand { get; }
    public ICommand MultiplicationCommand { get; }
    public ICommand DivisionCommand { get; }
    public ICommand SearchPercentCommand { get; }
    public ICommand SquareCommand { get; }
    public ICommand EqualsCommand { get; }
    public ICommand SaveMemoryCommand { get; }
    public ICommand ReadMemoryCommand { get; }
    public ICommand ClearMemoryCommand { get; }
    public ICommand ToggleModeCommand { get; }
    public ICommand ToggleHistoryCommand { get; }
    public ICommand ClearHistoryCommand { get; }
    public ICommand SelectHistoryCommand { get; }
    public ICommand ToggleAngleUnitCommand { get; }
    public ICommand ToggleScientificNotationCommand { get; }
    public ICommand ToggleSecondFunctionCommand { get; }
    public ICommand EngineeringFunctionCommand { get; }
    public ICommand EngineeringConstantCommand { get; }
    public ICommand EngineeringTokenCommand { get; }
    public ICommand EngineeringPowerCommand { get; }
    public ICommand EngineeringReciprocalCommand { get; }
    public ICommand EngineeringFactorialCommand { get; }
    public ICommand EngineeringModuloCommand { get; }
    public ICommand AddMemoryCommand { get; }
    public ICommand SubtractMemoryCommand { get; }

    public MainWindowViewModel()
    {
        NumberCommand = new RelayCommand(AddNumber);
        ChangeSymbolCommand = new RelayCommand(_ => ChangeSymbol());
        ClearAllCommand = new RelayCommand(_ => ClearAll());
        ClearCommand = new RelayCommand(_ => ClearLast());
        AdditionCommand = new RelayCommand(_ => AppendOperator('+'));
        SubtractionCommand = new RelayCommand(_ => AppendOperator('-'));
        MultiplicationCommand = new RelayCommand(_ => AppendOperator('*'));
        DivisionCommand = new RelayCommand(_ => AppendOperator('/'));
        SearchPercentCommand = new RelayCommand(_ => AppendOperator('%'));
        SquareCommand = new RelayCommand(_ => SquareCurrentOperand());
        EqualsCommand = new RelayCommand(_ => CalculateResult());
        SaveMemoryCommand = new RelayCommand(_ => SaveMemory());
        ReadMemoryCommand = new RelayCommand(_ => ReadMemory());
        ClearMemoryCommand = new RelayCommand(_ => Memory.PartMemory = string.Empty);
        ToggleModeCommand = new RelayCommand(_ => IsEngineeringMode = !IsEngineeringMode);
        ToggleHistoryCommand = new RelayCommand(_ => IsHistoryOpen = !IsHistoryOpen);
        ClearHistoryCommand = new RelayCommand(_ => ClearHistory());
        SelectHistoryCommand = new RelayCommand(SelectHistory);
        ToggleAngleUnitCommand = new RelayCommand(_ =>
        {
            _isDegreeMode = !_isDegreeMode;
            OnPropertyChanged(nameof(AngleUnitLabel));
        });
        ToggleScientificNotationCommand = new RelayCommand(_ => ToggleScientificNotation());
        ToggleSecondFunctionCommand = new RelayCommand(_ =>
        {
            _isSecondFunctionMode = !_isSecondFunctionMode;
            OnPropertyChanged(nameof(SecondFunctionLabel));
        });
        EngineeringFunctionCommand = new RelayCommand(InsertFunction);
        EngineeringConstantCommand = new RelayCommand(InsertConstant);
        EngineeringTokenCommand = new RelayCommand(InsertEngineeringToken);
        EngineeringPowerCommand = new RelayCommand(_ => AppendEngineeringOperator('^'));
        EngineeringReciprocalCommand = new RelayCommand(_ => InsertFunction("reciprocal"));
        EngineeringFactorialCommand = new RelayCommand(_ => AppendEngineeringSuffix("!"));
        EngineeringModuloCommand = new RelayCommand(_ => AppendEngineeringWordOperator("mod"));
        AddMemoryCommand = new RelayCommand(_ => ChangeMemory(1));
        SubtractMemoryCommand = new RelayCommand(_ => ChangeMemory(-1));

        HistoryItems.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasHistory));
            OnPropertyChanged(nameof(IsHistoryEmpty));
        };
        LoadHistory();
    }

    private void AddNumber(object? parameter)
    {
        string number = parameter?.ToString() ?? string.Empty;
        if (number.Length == 0 || number.Any(c => !char.IsAsciiDigit(c) && c != '.')) return;

        if (IsEngineeringMode)
        {
            AddEngineeringNumber(number);
            return;
        }

        AddStandardNumber(number);
    }

    private void AddStandardNumber(string number)
    {
        PrepareForNewInput(startNewCalculation: true);
        var (prefix, currentOperand) = SplitCurrentOperand(Calculations);

        if (number == ".")
        {
            if (currentOperand.Contains('.')) return;
            if (currentOperand.Length == 0 || currentOperand == "-") Calculations += "0";
            Calculations += number;
            return;
        }

        if (currentOperand is "0" or "-0")
        {
            string sign = currentOperand.StartsWith("-", StringComparison.Ordinal) ? "-" : string.Empty;
            Calculations = prefix + sign + (number == "00" ? "0" : number);
            return;
        }

        if (currentOperand.Length == 0 && number == "00")
        {
            Calculations += "0";
            return;
        }

        Calculations += number;
    }

    private void AddEngineeringNumber(string number)
    {
        PrepareForNewInput(startNewCalculation: true);
        int start = Calculations.Length;
        while (start > 0 && (char.IsAsciiDigit(Calculations[start - 1]) || Calculations[start - 1] == '.'))
            start--;
        string currentNumber = Calculations[start..];

        if (number == ".")
        {
            if (currentNumber.Contains('.')) return;
            if (currentNumber.Length == 0) Calculations += "0";
            Calculations += ".";
            return;
        }

        if (currentNumber == "0" && (start == 0 || IsOperandBoundary(Calculations[start - 1])))
        {
            Calculations = Calculations[..start] + (number == "00" ? "0" : number);
            return;
        }

        if (currentNumber.Length == 0 && number == "00")
        {
            Calculations += "0";
            return;
        }

        Calculations += number;
    }

    private static bool IsOperandBoundary(char character) =>
        char.IsWhiteSpace(character) || character is '(' or '^' or '+' or '-' or '*' or '/' ;

    private void ChangeSymbol()
    {
        PrepareForNewInput();
        if (string.IsNullOrWhiteSpace(Calculations)) return;

        if (IsEngineeringMode)
        {
            // Toggle a leading sign on the current numeric operand.
            int start = Calculations.Length;
            while (start > 0 && (char.IsAsciiDigit(Calculations[start - 1]) || Calculations[start - 1] == '.')) start--;
            if (start == Calculations.Length)
            {
                Calculations += "-";
                return;
            }
            if (start > 0 && Calculations[start - 1] == '-')
                Calculations = Calculations.Remove(start - 1, 1);
            else
                Calculations = Calculations.Insert(start, "-");
            return;
        }

        var (prefix, operand) = SplitCurrentOperand(Calculations);
        if (operand.Length == 0)
        {
            Calculations += "-";
            return;
        }

        Calculations = operand.StartsWith("-", StringComparison.Ordinal)
            ? prefix + operand[1..]
            : prefix + "-" + operand;
    }

    private void ClearAll()
    {
        _isShowingError = false;
        _isResultDisplayed = false;
        Calculations = DefaultCalculation;
    }

    private void ClearLast()
    {
        if (_isShowingError)
        {
            ClearAll();
            return;
        }

        _isResultDisplayed = false;
        if (Calculations.Length <= 1 ||
            (Calculations.Length == 2 && Calculations.StartsWith("-", StringComparison.Ordinal)))
        {
            Calculations = DefaultCalculation;
            return;
        }

        Calculations = Calculations[..^1];
        if (Calculations.Length == 0 || Calculations == "-") Calculations = DefaultCalculation;
    }

    private void AppendOperator(char operation)
    {
        PrepareForNewInput();
        if (IsEngineeringMode)
        {
            AppendEngineeringOperator(operation);
            return;
        }

        string text = Calculations.TrimEnd();
        if (text.Length == 0) text = DefaultCalculation;
        string[] tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length > 0 && CheckingOperators.IsOperator(tokens[^1]))
        {
            int tokensToRemove = tokens.Length > 1 && CheckingOperators.IsOperator(tokens[^2]) ? 2 : 1;
            text = string.Join(" ", tokens.Take(tokens.Length - tokensToRemove));
            if (text.Length == 0) text = DefaultCalculation;
        }

        Calculations = $"{text} {operation} ";
        _isResultDisplayed = false;
    }

    private void AppendEngineeringOperator(char operation)
    {
        PrepareForNewInput();
        string text = Calculations.TrimEnd();
        if (text.Length == 0) text = DefaultCalculation;

        if (text[^1] is '+' or '-' or '*' or '/' or '^')
        {
            if (operation == '-' && text[^1] != '-')
            {
                Calculations = text + " - ";
                return;
            }
            text = text[..^1].TrimEnd();
        }

        Calculations = $"{text} {operation} ";
        _isResultDisplayed = false;
    }

    private void AppendEngineeringWordOperator(string operation)
    {
        PrepareForNewInput();
        string text = Calculations.TrimEnd();
        if (text.Length == 0) text = DefaultCalculation;
        if (text[^1] is '+' or '-' or '*' or '/' or '^')
            text = text[..^1].TrimEnd();
        Calculations = $"{text} {operation} ";
        _isResultDisplayed = false;
    }

    private void SquareCurrentOperand()
    {
        if (IsEngineeringMode)
        {
            PrepareForNewInput();
            Calculations += "^2";
            return;
        }

        bool wasResultDisplayed = _isResultDisplayed;
        PrepareForNewInput();
        var (prefix, operand) = SplitCurrentOperand(Calculations);
        if (!TryParseNumber(operand, out decimal value))
        {
            ShowError("Введите число для возведения в квадрат.");
            return;
        }

        try
        {
            Calculations = prefix + (value * value).ToString(CultureInfo.InvariantCulture);
            _isResultDisplayed = wasResultDisplayed;
        }
        catch (OverflowException)
        {
            ShowError("Результат слишком большой.");
        }
    }

    private void InsertRandomValue()
    {
        if (_isShowingError || _isResultDisplayed || Calculations == DefaultCalculation)
        {
            Calculations = "rand";
        }
        else if (EndsWithValue(Calculations))
        {
            Calculations += " * rand";
        }
        else
        {
            Calculations += "rand";
        }

        _isShowingError = false;
        _isResultDisplayed = false;
    }

    private void InsertFunction(object? parameter)
    {
        string function = parameter?.ToString()?.ToLowerInvariant() ?? string.Empty;
        if (function.Length == 0) return;

        if (function == "rand")
        {
            InsertRandomValue();
            return;
        }

        if (_isShowingError) PrepareForNewInput(startNewCalculation: true);

        if (_isSecondFunctionMode)
        {
            function = function switch
            {
                "sin" => "asin",
                "cos" => "acos",
                "tan" => "atan",
                _ => function
            };
        }

        if (function == "reciprocal")
        {
            string current = Calculations;
            if (current == DefaultCalculation && !_isResultDisplayed)
                Calculations = "1 / (";
            else
                Calculations = $"1 / ({current})";
            _isResultDisplayed = false;
            return;
        }

        string expression = Calculations;
        if (expression == DefaultCalculation && !_isResultDisplayed)
        {
            Calculations = function + "(";
        }
        else if (_isResultDisplayed || EndsWithValue(expression))
        {
            Calculations = $"{function}({expression})";
        }
        else
        {
            Calculations += function + "(";
        }
        _isResultDisplayed = false;
    }

    private void InsertConstant(object? parameter)
    {
        string constant = parameter?.ToString()?.ToLowerInvariant() ?? string.Empty;
        if (constant is not ("pi" or "e")) return;
        PrepareForNewInput(startNewCalculation: true);
        if (Calculations == DefaultCalculation)
            Calculations = constant;
        else
        {
            if (EndsWithValue(Calculations)) Calculations += " * ";
            Calculations += constant;
        }
        _isResultDisplayed = false;
    }

    private void InsertEngineeringToken(object? parameter)
    {
        string token = parameter?.ToString() ?? string.Empty;
        if (token.Length == 0) return;
        PrepareForNewInput(startNewCalculation: true);
        if (token == "(" && Calculations == DefaultCalculation)
            Calculations = "(";
        else
            Calculations += token;
        _isResultDisplayed = false;
    }

    private void AppendEngineeringSuffix(string suffix)
    {
        PrepareForNewInput();
        Calculations += suffix;
        _isResultDisplayed = false;
    }

    private static bool EndsWithValue(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression)) return false;
        char last = expression.TrimEnd()[^1];
        return char.IsAsciiDigit(last) || last == ')' || char.IsLetter(last) || last == '!';
    }

    private void CalculateResult()
    {
        if (_isShowingError) return;

        string expression = Calculations.Trim();
        if (expression.Length == 0) return;

        try
        {
            string resultText;
            if (IsEngineeringMode)
            {
                _lastEngineeringResult = EngineeringExpressionParser.Evaluate(expression, _isDegreeMode);
                resultText = FormatEngineeringResult(_lastEngineeringResult);
            }
            else
            {
                decimal result = EvaluateStandardExpression(expression);
                resultText = result.ToString(CultureInfo.InvariantCulture);
            }

            Calculations = resultText;
            _isResultDisplayed = true;
            AddHistory(expression, resultText);
        }
        catch (DivideByZeroException)
        {
            ShowError("Деление на ноль невозможно.");
        }
        catch (OverflowException)
        {
            ShowError("Результат слишком большой.");
        }
        catch (FormatException exception)
        {
            ShowError(exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            ShowError(exception.Message);
        }
    }

    private static decimal EvaluateStandardExpression(string expression)
    {
        string[] tokens = expression.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return 0m;

        var values = new Stack<decimal>();
        var operators = new Stack<char>();
        bool expectingNumber = true;

        foreach (string token in tokens)
        {
            if (expectingNumber)
            {
                if (!TryParseNumber(token, out decimal number))
                    throw new FormatException("Проверьте порядок чисел и операторов.");
                values.Push(number);
                expectingNumber = false;
                continue;
            }

            if (!CheckingOperators.IsOperator(token))
                throw new FormatException("Проверьте порядок чисел и операторов.");

            char operation = token[0];
            while (operators.Count > 0 &&
                   Prioritizer.GetPriority(operators.Peek()) >= Prioritizer.GetPriority(operation))
                ArgonCalculatorEngine.Calculate(values, operators);

            operators.Push(operation);
            expectingNumber = true;
        }

        if (expectingNumber)
            throw new FormatException("После оператора необходимо ввести число.");

        while (operators.Count > 0) ArgonCalculatorEngine.Calculate(values, operators);
        if (values.Count != 1) throw new FormatException("Не удалось разобрать выражение.");
        return values.Pop();
    }

    private string FormatEngineeringResult(double value) =>
        value.ToString(_isScientificNotation ? "E" : "G15", CultureInfo.InvariantCulture);

    private void ToggleScientificNotation()
    {
        _isScientificNotation = !_isScientificNotation;
        if (IsEngineeringMode && _isResultDisplayed)
            Calculations = FormatEngineeringResult(_lastEngineeringResult);
    }

    private void SaveMemory()
    {
        if (_isShowingError || string.IsNullOrWhiteSpace(Calculations)) return;
        if (IsEngineeringMode && TryGetCurrentNumericValue(out double value))
            Memory.PartMemory = value.ToString("G15", CultureInfo.InvariantCulture);
        else
            Memory.PartMemory = Calculations;
    }

    private void ReadMemory()
    {
        if (string.IsNullOrWhiteSpace(Memory.PartMemory)) return;
        _isShowingError = false;
        _isResultDisplayed = false;
        if (IsEngineeringMode && Memory.PartMemory.Contains(','))
            Calculations = Memory.PartMemory.Replace(',', '.');
        else
            Calculations = Memory.PartMemory;
    }

    private void ChangeMemory(int direction)
    {
        if (!TryGetCurrentNumericValue(out double current)) return;
        double stored = double.TryParse(Memory.PartMemory, NumberStyles.Float, CultureInfo.InvariantCulture, out double memory)
            ? memory : 0d;
        Memory.PartMemory = (stored + direction * current).ToString("G15", CultureInfo.InvariantCulture);
    }

    private bool TryGetCurrentNumericValue(out double value)
    {
        try
        {
            value = IsEngineeringMode
                ? EngineeringExpressionParser.Evaluate(Calculations, _isDegreeMode)
                : (double)EvaluateStandardExpression(Calculations);
            return double.IsFinite(value);
        }
        catch
        {
            value = 0d;
            return false;
        }
    }

    private void AddHistory(string expression, string result)
    {
        HistoryItems.Insert(0, new CalculationHistoryItem
        {
            Expression = expression,
            Result = result,
            Timestamp = DateTime.Now.ToString("g", CultureInfo.CurrentCulture)
        });

        SaveHistory();
    }

    private void SelectHistory(object? parameter)
    {
        if (parameter is not CalculationHistoryItem item) return;
        _isShowingError = false;
        _isResultDisplayed = true;
        if (double.TryParse(item.Result, NumberStyles.Float, CultureInfo.InvariantCulture, out double result))
            _lastEngineeringResult = result;
        Calculations = item.Result;
        IsHistoryOpen = false;
    }

    private void ClearHistory()
    {
        HistoryItems.Clear();
        SaveHistory();
    }

    private void LoadHistory()
    {
        try
        {
            if (!File.Exists(HistoryFilePath)) return;
            string json = File.ReadAllText(HistoryFilePath);
            List<CalculationHistoryItem>? entries = JsonSerializer.Deserialize<List<CalculationHistoryItem>>(json);
            if (entries is null) return;
            foreach (CalculationHistoryItem item in entries)
            {
                if (!string.IsNullOrWhiteSpace(item.Expression) && !string.IsNullOrWhiteSpace(item.Result))
                    HistoryItems.Add(item);
            }
        }
        catch
        {
            // A damaged or inaccessible history file must not prevent the calculator from starting.
        }
    }

    private void SaveHistory()
    {
        try
        {
            string? directory = Path.GetDirectoryName(HistoryFilePath);
            if (directory is not null) Directory.CreateDirectory(directory);
            File.WriteAllText(HistoryFilePath, JsonSerializer.Serialize(HistoryItems));
        }
        catch
        {
            // History remains available in the current session when persistence is unavailable.
        }
    }

    private static bool TryParseNumber(string value, out decimal number) => decimal.TryParse(
        value,
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
        CultureInfo.InvariantCulture,
        out number);

    private static (string Prefix, string Operand) SplitCurrentOperand(string value)
    {
        int lastIndex = -1;
        int delimiterLength = 0;
        foreach (char operation in new[] { '+', '-', '*', '/', '%' })
        {
            string delimiter = $" {operation} ";
            int index = value.LastIndexOf(delimiter, StringComparison.Ordinal);
            if (index > lastIndex)
            {
                lastIndex = index;
                delimiterLength = delimiter.Length;
            }
        }

        if (lastIndex < 0) return (string.Empty, value);
        int prefixLength = lastIndex + delimiterLength;
        return (value[..prefixLength], value[prefixLength..]);
    }

    private void PrepareForNewInput(bool startNewCalculation = false)
    {
        if (_isShowingError)
        {
            _isShowingError = false;
            _isResultDisplayed = false;
            Calculations = DefaultCalculation;
            return;
        }

        if (startNewCalculation && _isResultDisplayed)
        {
            _isResultDisplayed = false;
            Calculations = DefaultCalculation;
        }
    }

    private void ShowError(string message)
    {
        _isShowingError = true;
        _isResultDisplayed = false;
        Calculations = message;
    }
}
