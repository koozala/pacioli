using Pacioli.CLI.Headless;

namespace Pacioli.CLI
{
    internal class Program
    {
        /*
         * The exit code is the result of the validation (see Worker.Run):
         * 0 = no validation, or the file is valid; 1 = the file is invalid;
         * 2 = the file cannot be read.
         */
        static int Main(string[] args)
        {
            /* The texts of the XRechnung rules are German, for example "übermittelt". */
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            var worker = new Worker(args);
            return worker.Run();
        }
    }
}
