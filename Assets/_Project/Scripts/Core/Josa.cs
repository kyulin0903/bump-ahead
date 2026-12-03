namespace BumpAhead
{
    // 받침에 따라 달라지는 조사
    public static class Josa
    {
        static bool HasFinal(string word)
        {
            for (int i = word.Length - 1; i >= 0; i--)
            {
                char c = word[i];
                if (c >= '가' && c <= '힣') return (c - '가') % 28 != 0;
                if (c == ' ') continue;
                return false;
            }
            return false;
        }

        // 이름 뒤에 주어 조사(이/가)
        public static string Subject(string word) => word + (HasFinal(word) ? "이" : "가");

        // 이름 뒤에 함께 조사(과/와)
        public static string With(string word) => word + (HasFinal(word) ? "과" : "와");
    }
}
