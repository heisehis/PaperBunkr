using System;

namespace cYo.Common.Text.FunctionParser
{
    public abstract record FunctionParameter
    {
        public event EventHandler<ParameterEventArgs>  EvalError;
        protected virtual void OnEvalError(ParameterEventArgs e)
        {
            EvalError?.Invoke(this, e);
        }
    }

    public class ParameterEventArgs
    {
        public string Message { get; set; }

        public ParameterEventArgs(string message)
        {
            Message = message;
        }
    }
}
