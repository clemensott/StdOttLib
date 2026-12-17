namespace StdOttStandard.TextSearch
{
    public class TextSearchResult<T>
    {
        public double Priority { get; }
        
        public T Data { get; }

        public TextSearchResult(double priority, T data)
        {
            Priority = priority;
            Data = data;
        }
    }
}