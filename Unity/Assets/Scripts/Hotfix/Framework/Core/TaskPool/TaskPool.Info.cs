using System;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace Hotfix.Framework.Core
{
	/// <summary>
	/// 任务池的任务信息查询分部：按序列编号或标签获取任务信息。
	/// </summary>
	public sealed partial class TaskPool<T> where T : TaskBase
	{
		/// <summary>
		/// 根据任务的序列编号获取任务的信息。
		/// </summary>
		/// <param name="serialId">要获取信息的任务的序列编号。</param>
		/// <returns>任务的信息。</returns>
		public TaskInfo GetTaskInfo(int serialId)
		{
			foreach (var workingAgent in m_workingAgentList)
			{
				var workingTask = workingAgent.Task;
				if (workingTask.SerialId != serialId) continue;
				return new TaskInfo(workingTask.SerialId, workingTask.Tag, workingTask.Priority, workingTask.UserData, workingTask.Done ? ETaskStatus.Done : ETaskStatus.Doing,
				                    workingTask.Description);
			}

			foreach (var waitingTask in m_waitingTaskList)
			{
				if (waitingTask.SerialId != serialId) continue;
				return new TaskInfo(waitingTask.SerialId, waitingTask.Tag, waitingTask.Priority, waitingTask.UserData, ETaskStatus.Todo, waitingTask.Description);
			}

			return default;
		}

		/// <summary>
		/// 根据任务的标签获取任务的信息。
		/// </summary>
		/// <param name="tag">要获取信息的任务的标签。</param>
		/// <returns>任务的信息。</returns>
		public TaskInfo[] GetTaskInfos(string tag)
		{
			var results = new List<TaskInfo>();
			GetTaskInfos(tag, results);
			return results.ToArray();
		}

		/// <summary>
		/// 根据任务的标签获取任务的信息。
		/// </summary>
		/// <param name="tag">要获取信息的任务的标签。</param>
		/// <param name="results">任务的信息。</param>
		public void GetTaskInfos(string tag, List<TaskInfo> results)
		{
			if (results == null) throw new InvalidOperationException("[TaskPool] 结果列表为空.");

			results.Clear();

			foreach (var workingAgent in m_workingAgentList)
			{
				var workingTask = workingAgent.Task;
				if (workingTask.Tag != tag) continue;
				results.Add(new TaskInfo(workingTask.SerialId, workingTask.Tag, workingTask.Priority,
				                         workingTask.UserData, workingTask.Done ? ETaskStatus.Done : ETaskStatus.Doing, workingTask.Description));
			}

			foreach (var waitingTask in m_waitingTaskList)
			{
				if (waitingTask.Tag != tag) continue;
				results.Add(new TaskInfo(waitingTask.SerialId, waitingTask.Tag, waitingTask.Priority,
				                         waitingTask.UserData, ETaskStatus.Todo, waitingTask.Description));
			}
		}

		/// <summary>
		/// 获取所有任务的信息。
		/// </summary>
		/// <returns>所有任务的信息。</returns>
		public TaskInfo[] GetAllTaskInfos()
		{
			var index   = 0;
			var results = new TaskInfo[m_workingAgentList.Count + m_waitingTaskList.Count];
			foreach (var workingAgent in m_workingAgentList)
			{
				var workingTask = workingAgent.Task;
				results[index++] = new TaskInfo(workingTask.SerialId, workingTask.Tag, workingTask.Priority,
				                                workingTask.UserData, workingTask.Done ? ETaskStatus.Done : ETaskStatus.Doing, workingTask.Description);
			}

			foreach (var waitingTask in m_waitingTaskList)
			{
				results[index++] = new TaskInfo(waitingTask.SerialId, waitingTask.Tag, waitingTask.Priority,
				                                waitingTask.UserData, ETaskStatus.Todo, waitingTask.Description);
			}

			return results;
		}

		/// <summary>
		/// 获取所有任务的信息。
		/// </summary>
		/// <param name="results">所有任务的信息。</param>
		public void GetAllTaskInfos(List<TaskInfo> results)
		{
			if (results == null) throw new InvalidOperationException("[TaskPool] 结果列表为空.");

			results.Clear();

			foreach (var workingAgent in m_workingAgentList)
			{
				var workingTask = workingAgent.Task;
				results.Add(new TaskInfo(workingTask.SerialId, workingTask.Tag, workingTask.Priority,
				                         workingTask.UserData, workingTask.Done ? ETaskStatus.Done : ETaskStatus.Doing, workingTask.Description));
			}

			foreach (var waitingTask in m_waitingTaskList)
			{
				results.Add(new TaskInfo(waitingTask.SerialId, waitingTask.Tag, waitingTask.Priority,
				                         waitingTask.UserData, ETaskStatus.Todo, waitingTask.Description));
			}
		}
	}
}
