using System.Globalization;

namespace backend_dotnet.Services;

// Bộ đọc chỉ nhận số, biến và phép toán. Công thức không thể gọi hàm hay chạy mã.
internal sealed class PayrollFormula(string text, IReadOnlyDictionary<string, decimal>? variables)
{
    private int position;

    public decimal Evaluate()
    {
        var value = Expression();
        SkipWhitespace();
        if (position != text.Length) throw SyntaxError();
        return value;
    }

    private decimal Expression()
    {
        var value = Product();
        while (true)
        {
            if (Take('+')) value = Combine(value, Product(), '+');
            else if (Take('-')) value = Combine(value, Product(), '-');
            else return value;
        }
    }

    private decimal Product()
    {
        var value = Operand();
        while (true)
        {
            if (Take('*')) value = Combine(value, Operand(), '*');
            else if (Take('/')) value = Combine(value, Operand(), '/');
            else return value;
        }
    }

    private decimal Operand()
    {
        if (Take('+')) return Operand();
        if (Take('-')) return -Operand();
        if (Take('('))
        {
            var value = Expression();
            if (!Take(')')) throw SyntaxError();
            return value;
        }

        if (position == text.Length) throw SyntaxError();
        var start = position;
        if (char.IsAsciiLetter(text[position]) || text[position] == '_')
        {
            while (position < text.Length && (char.IsAsciiLetterOrDigit(text[position]) || text[position] == '_')) position++;
            var name = text[start..position];
            if (variables is null) return 0m;
            return variables.TryGetValue(name, out var value) ? value
                : throw new FormatException($"Không tìm thấy biến {name}. Kiểm tra mã và thứ tự thành phần.");
        }

        while (position < text.Length && (char.IsAsciiDigit(text[position]) || text[position] == '.')) position++;
        if (!decimal.TryParse(text.AsSpan(start, position - start), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var number)) throw SyntaxError();
        return number;
    }

    private decimal Combine(decimal left, decimal right, char op)
    {
        // Khi lưu mẫu, chỉ đọc cú pháp. Khi tính lương, mới kiểm tra giá trị thực của mẫu số.
        if (variables is null) return 0m;
        return op switch
        {
            '+' => left + right,
            '-' => left - right,
            '*' => left * right,
            '/' => right == 0m ? throw new FormatException("Không thể chia cho 0.") : left / right,
            _ => throw new InvalidOperationException()
        };
    }

    private bool Take(char token)
    {
        SkipWhitespace();
        if (position == text.Length || text[position] != token) return false;
        position++;
        return true;
    }

    private void SkipWhitespace()
    {
        while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
    }

    private FormatException SyntaxError() => new($"Công thức sai cú pháp tại vị trí {position + 1}.");
}
