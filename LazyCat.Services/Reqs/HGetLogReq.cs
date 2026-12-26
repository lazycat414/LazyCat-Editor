using LazyCat.Core;
using LazyCat.Core.Logger;
using System;

namespace LazyCat.Services.Reqs
{
    internal class HGetLogReq : BaseReqHandler<GetLogReq, GetLogRes>
    {
        private const int DefaultMaxCount = 100;
        private const int MaxCountLimit = 500;

        protected override GetLogRes OnHandle(GetLogReq req)
        {
            var logger = ILogger.GlobalLogger;
            int count = req.max_count <= 0 ? DefaultMaxCount : Math.Min(req.max_count, MaxCountLimit);

            using var temp = CEM.TempList<LogEntry>();
            logger.GetRange(0, count, temp, req.level, req.reverse);

            var logs = new LogItemDto[temp.Count];
            for (int i = 0; i < temp.Count; i++)
            {
                var entry = temp[i];
                logs[i] = new LogItemDto
                {
                    id = entry.Id,
                    time = entry.Time,
                    level = entry.Level,
                    message = entry.Message,
                    caller_file = entry.CallerFile,
                    caller_member = entry.CallerMember,
                    caller_line = entry.CallerLine
                };
            }

            return new GetLogRes
            {
                logs = logs,
                total_count = logger.LogCount
            };
        }
    }

    internal class HClearLogReq : BaseReqHandler<ClearLogReq>
    {
        protected override BaseRes OnHandle(ClearLogReq req)
        {
            ILogger.GlobalLogger.Clear();

            return Success();
        }
    }
}