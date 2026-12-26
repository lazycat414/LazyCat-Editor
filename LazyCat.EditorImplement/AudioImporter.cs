using LazyCat.Core;
using LazyCat.Core.Dto;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace LazyCat.EditorImplement
{



    internal class AudioImporter: IAudioImporter
    {
        static AudioDataDto Load2D(string source_path)
        {
            using AudioFileReader reader = new(source_path);

            // 2. 【关键】强制转换为 16位 PCM 格式
            // OpenAL 对 16位 Int 的支持最稳
            var outFormat = new WaveFormat(reader.WaveFormat.SampleRate, 16, reader.WaveFormat.Channels);

            // 使用 SampleToWaveProvider16 转换器
            var pcm16Provider = new SampleToWaveProvider16(reader);

            // 3. 准备缓冲区
            // 注意：转换后，总字节数会减半（从 32位变 16位）
            // reader.Length 是 32位时的字节数，所以我们按照比例计算
            int bytesPerSample = 2; // 16位 = 2字节
            long totalSamples = reader.Length / 4; // 原始是 32位(4字节)
            int pcm16ByteCount = (int)(totalSamples * bytesPerSample);

            RArray<byte> ba = new RArray<byte>(pcm16ByteCount,false);

            int read = pcm16Provider.Read(ba.Buffer, 0, ba.length);

            AudioDataDto dto;
            dto.channel = reader.WaveFormat.Channels;
            dto.ssample_rate = reader.WaveFormat.SampleRate;
            dto.data = ba;
            dto.success = true;

            return dto;
        }

        static AudioDataDto Load3D(string source_path)
        {
            using AudioFileReader reader = new(source_path);

            // 1. 处理声道转换：如果是多声道，转为单声道
            ISampleProvider sampleProvider = reader;
            if (reader.WaveFormat.Channels > 1)
            {
                // StereoToMonoSampleProvider 会将多声道混合为单声道 (Float32)
                sampleProvider = new StereoToMonoSampleProvider(reader)
                {
                    LeftVolume = 0.5f, // 防止混合后溢出，通常各取一半音量
                    RightVolume = 0.5f
                };
            }

            // 2. 将 Float32 转换为 16位 PCM (Int16)
            var pcm16Provider = new SampleToWaveProvider16(sampleProvider);

            // 3. 计算缓冲区大小
            // 原始长度 (reader.Length) 是基于 32位(4字节)和原始声道的
            // 我们需要计算“总帧数”，然后乘以单声道 16位(2字节) 的大小
            long totalFrames = reader.Length / (4 * reader.WaveFormat.Channels);
            int pcm16ByteCount = (int)(totalFrames * 2); // 单声道每帧只有2个字节

            RArray<byte> ba = new RArray<byte>(pcm16ByteCount, false);

            // 实际读取数据
            int read = pcm16Provider.Read(ba.Buffer, 0, ba.length);

            AudioDataDto dto;
            dto.channel = 1;
            dto.ssample_rate = reader.WaveFormat.SampleRate;
            dto.data = ba;
            dto.success = true;

            return dto;

        }

        public void Import(string source, string save_path, AudioType t)
        {
            AudioDataDto dto = (t == AudioType.Audio3D) ? Load3D(source) : Load2D(source);

            if (!dto.success)
            {
                ILogger.GlobalLogger.Error($"Import failed: {source}",541);
                return;
            }

            try
            {
                // 确保目标目录存在
                string dir = Path.GetDirectoryName(save_path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                // 2. 将数据持久化为自定义二进制格式 (.bin 或 .pcm)
                using FileStream fs = new FileStream(save_path, FileMode.Create);

                using BinaryWriter writer = new BinaryWriter(fs);

                fs.Position = 0;
                writer.Write(stackalloc byte[64]);
                fs.Position = 0;
                writer.Write(dto.channel);      // 写入声道数 (Int32)
                writer.Write(dto.ssample_rate); // 写入采样率 (Int32)
                writer.Write(dto.data.length);  // 写入数据长度 (Int32)

                fs.Position = 64;


                // 写入原始 PCM 字节数组
                // 假设 RArray 的 Buffer 可以直接访问
                writer.Write(dto.data.Buffer, 0, dto.data.length);
            }
            catch (Exception ex)
            {
                ILogger.GlobalLogger.Error(ex, 575);
            }
            finally
            {
                // 释放转换时产生的临时内存
                dto.Dispose();
            }
        }


    }
}
