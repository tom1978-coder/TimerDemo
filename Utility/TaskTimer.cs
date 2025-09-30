using System.ComponentModel;
using System.Diagnostics;
using System.Timers;
using static TimerDemo.Utility.TaskEventArgs;
using Timer = System.Timers.Timer;

namespace TimerDemo.Utility
{
    public class TaskEventArgs : ProgressChangedEventArgs
    {
        public string Message { get; private set; }
        public string TimeElapsed { get; private set; }
        public TaskTimerStatus Status { get; private set; }
        public bool IsSubTask { get; private set; }
        public bool HasStarted { get; private set; }

        public enum TaskTimerStatus
        {
            Started,
            Completed,
            Error,
            Expired,
            Stopped,
            Cancelled,
            Alert,
            Info
        }

        public TaskEventArgs(bool isSubTask, bool hasStarted, string message, string timeElapsed, int progressPercentage, TaskTimerStatus status) : base(progressPercentage, null)
        {
            Message = message;
            Status = status;
            TimeElapsed = timeElapsed;
            IsSubTask = isSubTask;
            HasStarted = hasStarted;
        }
    }

    public class TaskViewModel
    {
        public required string Timestamp { get; set; }
        public required string Message { get; set; }
        public required TaskTimerStatus TaskTimerStatus { get; set; }
        public bool IsSubTask { get; set; }
        public string? TimeElapsed { get; set; }    
    }


    public class TaskTimer : IDisposable
    {
        public TaskTimer? ParentTask { get; private set; } = null;
        public IList<TaskTimer> SubTasks { get; private set; } = [];

        public string Name { get; private set; } = default!;

        // configurable properties
        public string? StartMessage { get; set; }
        public string? CompleteMessage { get; set; }
        public int? PercentOfWorkForParentTask { get; set; }

        // triggers Expired event if task has not stopped before this time
        public double? ExpirationInSeconds { get; set; }
        public string? ExpireMessage { get; set; }

        // triggers Error event if task has run past this time
        public double? MaxDurationInSeconds { get; set; }
        public string? MaxDurationMessage { get; set; }
        
        public Stopwatch StopWatch { get; private set; }

        public Timer? ExpirationTimer { get; private set; }
        public Timer? DurationTimer { get; private set; }

        public bool IsRunning => StopWatch.IsRunning;

        public bool IsStarted { get; private set; } = false;
        public bool IsComplete { get; private set; } = false;
        public bool IsStopped { get; private set; } = false;
        public bool IsError { get; private set; } = false;

        private readonly bool IsSubTask = false;
 
        private readonly IProgress<TaskEventArgs>? Progress;

        public event EventHandler<TaskEventArgs>? OnCancelEvent;


        public TaskTimer(string name, IProgress<TaskEventArgs>? progress, 
            TaskTimer? parentTask = null)
        {
            Name = name;
            StopWatch = new Stopwatch();
            Progress = progress;

            if (parentTask != null) 
            {
                ParentTask = parentTask;
                ParentTask?.AddSubTask(this);
                IsSubTask = true;
            }
        }

        public void AddSubTask(TaskTimer task)
        {
            SubTasks.Add(task);
        }   

        private void OnMaxDurationEvent(object source, ElapsedEventArgs e)
        {
            if (IsRunning)
            {
                var info = MaxDurationMessage ?? $"{Name} has exceeded its duration.";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Error);

                Progress?.Report(eventArgs);

                DurationTimer?.Stop();
                ExpirationTimer?.Stop();
            }
        }

        private void OnExpirationEvent(object source, ElapsedEventArgs e)
        {
            if (IsRunning && !IsError)
            {
                var info =  ExpireMessage ?? $"{Name} has expired.";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Expired);

                Progress?.Report(eventArgs);

                DurationTimer?.Stop();
                ExpirationTimer?.Stop();
            }
        }

        public void Start()
        {
            if (IsStopped)
            {
                var info = $"Start Error: {Name} has stopped";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Error);

                Progress?.Report(eventArgs);
            } 
            else if (IsComplete)
            {
                var info = $"Start Error: {Name} has already completed";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Error);

                Progress?.Report(eventArgs);
            }
            else if (IsStarted)
            {
                var info = $"Start Error: {Name} already started";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Error);

                Progress?.Report(eventArgs);
            }
            else
            {
                var info = StartMessage ?? $"Starting {Name}";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Started);

                if (ExpirationInSeconds.HasValue && ExpirationInSeconds > 0)
                {
                    ExpirationTimer = new Timer();
                    ExpirationTimer.Interval = ExpirationInSeconds.Value * 1000;
                    ExpirationTimer.Elapsed += (source, e) => OnExpirationEvent(this, e);
                    ExpirationTimer.Start();
                }

                if (MaxDurationInSeconds.HasValue && MaxDurationInSeconds > 0)
                {
                    DurationTimer = new Timer();
                    DurationTimer.Interval = MaxDurationInSeconds.Value * 1000;
                    DurationTimer.Elapsed += (source, e) => OnMaxDurationEvent(this, e);
                    DurationTimer.Start();
                }

                StopWatch.Restart();
                IsStarted = true;

                Progress?.Report(eventArgs);
            }
        }

        public void Complete()
        {
            DurationTimer?.Stop();

            if (!IsStarted)
            {
                var info = $"Complete Error: {Name} hasn't started";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Error);

                Progress?.Report(eventArgs);
            }
            else if (IsStopped)
            {
                var info = $"Complete Error: {Name} has stopped";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Error);

                Progress?.Report(eventArgs);
            }
            else if (IsComplete)
            {
                var info = $"Complete Error: {Name} already completed";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Error);

                Progress?.Report(eventArgs);
            }
            else
            {
                var activeSubTask = SubTasks.Where(t => !t.IsComplete).FirstOrDefault();

                if (activeSubTask != null)
                {
                    var info = $"Complete Error: Subtask {activeSubTask.Name} not completed";
                    var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Error);

                    Progress?.Report(eventArgs);
                } 
                else
                {
                    IsComplete = true;

                    var percentageComplete = (IsSubTask) ? GetProgressPercentage(this) : 100;

                    var info = CompleteMessage ?? $"Completed {Name}";
                    var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), percentageComplete, TaskTimerStatus.Completed);

                    Progress?.Report(eventArgs);

                    // master task complete -> stop all subtasks
                    if (!IsSubTask)
                    {
                        foreach (var subtask in SubTasks)
                        {
                            subtask.Stop();
                        }
                    }
                }
            }
        }


        public void Cancel()
        {
            ExpirationTimer?.Stop();
            DurationTimer?.Stop();
            StopWatch.Stop();

            if (!IsComplete)
            {
                var info = $"Cancelled {Name}";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Cancelled);
                Progress?.Report(eventArgs);

                OnCancelEvent?.Invoke(this, eventArgs);

                foreach (var subtask in SubTasks)
                {
                    subtask.Cancel();
                }
            }
        }


        public void Stop()
        {
            ExpirationTimer?.Stop();
            DurationTimer?.Stop();
            StopWatch.Stop();

            if (!IsStarted)
            {
                var info = $"Stop Error: {Name} hasn't started";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Error);

                Progress?.Report(eventArgs);
            }
            else if (!IsComplete)
            {
                var info = $"Stop Error: {Name} hasn't completed";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Error);

                Progress?.Report(eventArgs);
            } 
            else
            {
                var info = $"Stopped Task {Name}";
                var eventArgs = new TaskEventArgs(IsSubTask, IsStarted, info, GetElapsedTime(), 0, TaskTimerStatus.Stopped);

                Progress?.Report(eventArgs);
            }

            foreach (var subtask in SubTasks)
            {
                subtask.Stop();
            }

            IsStarted = false;
            IsStopped = true;
        }

        public void Restart()
        {
            IsStarted = false;
            IsComplete = false;
            IsStopped = false;
            IsError = false;

            Start();
        }

        private int GetProgressPercentage(TaskTimer taskTimer)
        {
            if (taskTimer.ParentTask != null)
            {
                return GetProgressPercentage(taskTimer.ParentTask);
            }

            if (taskTimer.SubTasks.Count == 0) return 0;

            // get progress for all primary tasks
            int cumulativePercentComplete = 0;
            foreach (var subtask in taskTimer.SubTasks)
            {
                var percentComplete = GetProgressPercentage(subtask, subtask.PercentOfWorkForParentTask);
                cumulativePercentComplete += percentComplete;
            }

            return cumulativePercentComplete;
        }

        private int GetProgressPercentage(TaskTimer taskTimer, int? percentOfTotalWork)
        {
            if (taskTimer.IsComplete)
            {
                var percentOfWorkForParentTask = percentOfTotalWork ?? 0;
                return percentOfWorkForParentTask;
            } 
            else
            {
                if (taskTimer.SubTasks.Count == 0 || taskTimer.PercentOfWorkForParentTask == null)
                {
                    return 0;
                }

                foreach (var subtask in taskTimer.SubTasks)
                {
                    var percentOfWork = 0;

                    if (subtask.PercentOfWorkForParentTask > 0)
                    {
                        percentOfWork = (int)(taskTimer.PercentOfWorkForParentTask * subtask.PercentOfWorkForParentTask / 100);
                    }

                    return GetProgressPercentage(subtask, percentOfWork);
                }
            }

            return 0;
        }

        public string GetElapsedTime()
        {
            // Get the elapsed time as a TimeSpan value.
            TimeSpan ts = StopWatch.Elapsed;

            // Format and display the TimeSpan value.
            string elapsedTime = String.Format("{1:00}:{2:00}.{3:00}",
                ts.Hours, ts.Minutes, ts.Seconds,
                ts.Milliseconds / 10);

            return elapsedTime;
        }

        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
    }
}
