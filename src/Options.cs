using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;

namespace QZ
{
    class Options
    {
        public int Minutes = 60, MB = 2, Seconds = 15, Bad = 2, Good = 2, Gain = 18, Hold = 300, Rate = 65, Delay = 15, Steady = 20;
        public void Validate()
        {
            if (Minutes < 15 || Minutes > 1440 || MB < 1 || MB > 10 || Seconds < 8 || Seconds > 180 || Bad < 1 || Bad > 8 || Good < 1 || Good > 8 || Gain < 0 || Gain > 100 || Hold < 0 || Hold > 7200)
                throw new Hint("请按各项旁边的范围填写整数。");
            if (Rate < 0 || Delay < 0 || Steady < 0 || Rate > 100 || Delay > 100 || Steady > 100 || Rate + Delay + Steady != 100)
                throw new Hint("速度、延迟、稳定三项权重合计应为 100。");
        }

        public static Options Preset(int n)
        {
            if (n == 1)
                return new Options
                {
                    Rate = 40,
                    Delay = 30,
                    Steady = 30
                };
            if (n == 2)
                return new Options
                {
                    Rate = 20,
                    Delay = 55,
                    Steady = 25
                };
            if (n == 3)
                return new Options
                {
                    Rate = 30,
                    Delay = 15,
                    Steady = 55
                };
            return new Options();
        }

        public double Estimate(int count) => count * MB * 43200d / Minutes / 1000;
    }

    class Portable
    {
        public string Format = "Qingzhou/1";
        public Options Settings;
        public static Options Open(string file)
        {
            try
            {
                if (new FileInfo(file).Length > 16384)
                    throw new FormatException();
                string text = File.ReadAllText(file);
                if (!text.Contains(@"""Format"""))
                    throw new FormatException();
                var x = J.Parse<Portable>(text);
                if (x.Format != "Qingzhou/1" || x.Settings == null)
                    throw new FormatException();
                x.Settings.Validate();
                return x.Settings;
            }
            catch
            {
                throw new Hint("请选择由轻舟导出的有效偏好文件。");
            }
        }
    }
}
