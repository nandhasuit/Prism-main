using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Messaging.Interfaces;

namespace Prism.Pipeline.Listeners.Base;

/// <summary>
/// Abstract base class for all Kafka-driven pipeline stage listeners.
/// Provides a complete consume → process → produce → commit loop with:
/// <list type="bullet">
///   <item>Configurable retry with linear back-off</item>
///   <item>Automatic dead-letter-queue (DLQ) routing after all retries are exhausted</item>
///   <item>Explicit offset commit — no message is ever marked "done" until processing succeeds</item>
///   <item>Graceful shutdown on <see cref="CancellationToken"/> cancellation</item>
/// </list>
/// </summary>
/// <typeparam name="TIn">The message type consumed from the input topic.</typeparam>
/// <typeparam name="TOut">The message type produced to the output topic on success.</typeparam>
public abstract class KafkaStageListenerBase<TIn, TOut> : BackgroundService
    where TIn : class
    where TOut : class
{
    private readonly IKafkaConsumer<TIn> consumer;
    private readonly IKafkaProducer<TOut> producer;
    private readonly IKafkaProducer<TIn> dlqProducer;
    /// <summary>Topic naming service — available to subclasses for resolving topic names in abstract properties.</summary>
    protected readonly ITopicNamingService topicNaming;
    private readonly IOptions<KafkaOptions> options;
    /// <summary>Logger — available to subclasses for stage-specific diagnostic output.</summary>
    protected readonly ILogger logger;

    /// <summary>
    /// Initializes the listener with all required Kafka infrastructure.
    /// </summary>
    /// <param name="consumer">Consumer that reads <typeparamref name="TIn"/> messages from the input topic.</param>
    /// <param name="producer">Producer that writes <typeparamref name="TOut"/> messages to the output topic on success.</param>
    /// <param name="dlqProducer">Producer that writes the original <typeparamref name="TIn"/> message to the DLQ when all retries are exhausted.</param>
    /// <param name="topicNaming">Service used by subclasses to resolve topic names from a credit union ID.</param>
    /// <param name="options">Kafka options supplying retry count, delay, and connection settings.</param>
    /// <param name="logger">Logger scoped to the concrete subclass.</param>
    protected KafkaStageListenerBase(
        IKafkaConsumer<TIn> consumer,
        IKafkaProducer<TOut> producer,
        IKafkaProducer<TIn> dlqProducer,
        ITopicNamingService topicNaming,
        IOptions<KafkaOptions> options,
        ILogger logger)
    {
        this.consumer    = consumer;
        this.producer    = producer;
        this.dlqProducer = dlqProducer;
        this.topicNaming = topicNaming;
        this.options     = options;
        this.logger      = logger;
    }

    // ── Identity ──────────────────────────────────────────────────────────────

    /// <summary>Credit union identifier this listener is scoped to.</summary>
    protected abstract string CuId { get; }

    /// <summary>Human-readable stage name used in log messages (e.g. "Ingestion", "Transform").</summary>
    protected abstract string StageName { get; }

    /// <summary>Kafka topic this listener consumes from.</summary>
    protected abstract string InputTopic { get; }

    /// <summary>Kafka topic this listener produces to on successful processing.</summary>
    protected abstract string OutputTopic { get; }

    /// <summary>Kafka DLQ topic where unprocessable messages are forwarded after all retries are exhausted.</summary>
    protected abstract string DlqTopic { get; }

    // ── Core processing ───────────────────────────────────────────────────────

    /// <summary>
    /// Performs the stage-specific work for a single message.
    /// </summary>
    /// <param name="message">The deserialized input message.</param>
    /// <param name="ct">Token to observe for cancellation.</param>
    /// <returns>
    /// The output message to forward to the next stage, or <c>null</c> if there is no
    /// downstream message to produce (e.g. terminal stage or intentional abort).
    /// </returns>
    protected abstract Task<TOut?> ProcessAsync(TIn message, CancellationToken ct);

    // ── Utilities ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Attempts to delete a temp file, logging a warning on failure instead of throwing.
    /// Safe to call with a <c>null</c> or empty path.
    /// </summary>
    /// <param name="path">Path of the file to delete, or <c>null</c> to no-op.</param>
    protected void TryDeleteFile(string? path)
    {
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            File.Delete(path);
            logger.LogDebug("[{Stage}] Deleted temp file {Path}", StageName, path);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[{Stage}] Failed to delete temp file {Path}", StageName, path);
        }
    }

    // ── Optional hooks ────────────────────────────────────────────────────────

    /// <summary>
    /// Called after a message is processed and committed successfully.
    /// Override to emit domain events, update metrics, or trigger side effects.
    /// </summary>
    /// <param name="input">The original input message.</param>
    /// <param name="output">The output produced, or <c>null</c> for terminal stages.</param>
    /// <param name="ct">Token to observe for cancellation.</param>
    protected virtual Task OnSuccessAsync(TIn input, TOut? output, CancellationToken ct) => Task.CompletedTask;

    /// <summary>
    /// Called after a message is committed successfully, with precise stage timing.
    /// Override to record <c>PipelineStageTiming</c> and update <c>BatchJourney</c> rows.
    /// </summary>
    /// <param name="input">The original input message.</param>
    /// <param name="output">The output produced, or <c>null</c> for terminal stages.</param>
    /// <param name="startedAt">When <see cref="ProcessAsync"/> was invoked.</param>
    /// <param name="completedAt">When <see cref="ProcessAsync"/> returned (after commit).</param>
    /// <param name="ct">Token to observe for cancellation.</param>
    protected virtual Task OnStageCompletedAsync(
        TIn input, TOut? output,
        DateTimeOffset startedAt, DateTimeOffset completedAt,
        CancellationToken ct) => Task.CompletedTask;

    /// <summary>
    /// Called after each failed attempt before the next retry (or before DLQ routing on the final attempt).
    /// Override to emit retry events, increment counters, or log structured diagnostics.
    /// </summary>
    /// <param name="input">The input message that failed processing.</param>
    /// <param name="ex">The exception thrown by <see cref="ProcessAsync"/>.</param>
    /// <param name="attempt">The 1-based attempt number that just failed.</param>
    /// <param name="ct">Token to observe for cancellation.</param>
    protected virtual Task OnFailureAsync(TIn input, Exception ex, int attempt, CancellationToken ct) => Task.CompletedTask;

    /// <summary>
    /// Called exactly once after all retries are exhausted, before the raw message is written
    /// to the DLQ topic. Override to produce a structured <c>StageFailedEvent</c> with full
    /// failure context (reason, serialized payload, correlation ID). This fires only on the
    /// final failure — not on every retry attempt — so operators see exactly one structured
    /// failure record per unprocessable message.
    /// </summary>
    /// <param name="input">The original input message that could not be processed.</param>
    /// <param name="lastException">The exception thrown by the final retry attempt.</param>
    /// <param name="ct">Token to observe for cancellation.</param>
    protected virtual Task OnDlqAsync(TIn input, Exception lastException, CancellationToken ct) => Task.CompletedTask;

    // ── Main loop ─────────────────────────────────────────────────────────────

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        // Yield immediately so BackgroundService.StartAsync receives an incomplete Task.
        // Without this, the synchronous path through Subscribe → Consume (which blocks)
        // runs on the host startup thread — blocking all subsequent hosted services
        // (Transform, Schema, etc.) from starting, and preventing Kestrel from binding.
        await Task.Yield();

        // STEP 1: Tell Kafka which topic to read from.
        // This registers the consumer in its consumer group so Kafka knows which
        // partitions to assign to this instance.
        consumer.Subscribe(InputTopic);
        logger.LogInformation("[{Stage}] Started. Listening on {Topic}", StageName, InputTopic);

        while (!ct.IsCancellationRequested)
        {
            KafkaMessage<TIn>? consumed = null;
            try
            {
                // STEP 2: Wait for Kafka to deliver the next message.
                // This BLOCKS until a message arrives — no CPU wasted polling.
                // If the application is stopping, Consume() throws OperationCanceledException.
                consumed = consumer.Consume(ct);

                logger.LogDebug(
                    "[{Stage}] CU {CuId} received message from {Topic}",
                    StageName, CuId, InputTopic);

                bool       succeeded     = false;
                Exception? lastException = null;

                for (int attempt = 1; attempt <= options.Value.RetryAttempts; attempt++)
                {
                    try
                    {
                        logger.LogDebug(
                            "[{Stage}] CU {CuId} attempt {Attempt}/{Max} — starting ProcessAsync",
                            StageName, CuId, attempt, options.Value.RetryAttempts);

                        // STEP 3: Do the actual work (download / transform / validate / save).
                        // This is the only place that calls stage-specific logic.
                        DateTimeOffset stageStartedAt = DateTimeOffset.UtcNow;
                        TOut? output = await ProcessAsync(consumed.Value, ct).ConfigureAwait(false);
                        DateTimeOffset stageCompletedAt = DateTimeOffset.UtcNow;

                        // STEP 4: If there is a result, put it on the next stage's topic.
                        // Returning null means this is a terminal stage or the message was
                        // intentionally discarded (e.g. validation failure with no downstream).
                        if (output is not null)
                        {
                            await producer.ProduceAsync(OutputTopic, output, ct).ConfigureAwait(false);
                            logger.LogDebug(
                                "[{Stage}] CU {CuId} forwarded result to {OutputTopic}",
                                StageName, CuId, OutputTopic);
                        }
                        else
                        {
                            logger.LogDebug(
                                "[{Stage}] CU {CuId} ProcessAsync returned null — no downstream message produced",
                                StageName, CuId);
                        }

                        // STEP 5: Tell Kafka we finished this message successfully.
                        // ONLY NOW does Kafka advance the offset.
                        // If we crashed before this line, Kafka would re-deliver on restart.
                        // This is the guarantee that no message is silently dropped.
                        consumer.Commit();
                        logger.LogDebug(
                            "[{Stage}] CU {CuId} offset committed — message marked complete",
                            StageName, CuId);

                        await OnStageCompletedAsync(consumed.Value, output, stageStartedAt, stageCompletedAt, ct).ConfigureAwait(false);
                        await OnSuccessAsync(consumed.Value, output, ct).ConfigureAwait(false);
                        succeeded = true;

                        logger.LogInformation(
                            "[{Stage}] CU {CuId} processed successfully (attempt {Attempt}/{Max}, duration {DurationMs}ms)",
                            StageName, CuId, attempt, options.Value.RetryAttempts,
                            (long)(stageCompletedAt - stageStartedAt).TotalMilliseconds);
                        break;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        lastException = ex;

                        logger.LogWarning(ex,
                            "[{Stage}] CU {CuId} attempt {Attempt}/{Max} failed — {ExceptionType}: {Reason}",
                            StageName, CuId, attempt, options.Value.RetryAttempts,
                            ex.GetType().Name, ex.Message);

                        await OnFailureAsync(consumed.Value, ex, attempt, ct).ConfigureAwait(false);

                        if (attempt < options.Value.RetryAttempts)
                        {
                            // Wait before retrying — each attempt waits a bit longer
                            // (linear back-off: delay * attempt).
                            int delayMs = options.Value.RetryDelayMs * attempt;
                            logger.LogDebug(
                                "[{Stage}] CU {CuId} retrying in {DelayMs}ms (attempt {Next}/{Max})",
                                StageName, CuId, delayMs, attempt + 1, options.Value.RetryAttempts);
                            await Task.Delay(delayMs, ct).ConfigureAwait(false);
                        }
                    }
                }

                if (!succeeded)
                {
                    // STEP 6: All retries exhausted — send to DLQ so the message is not lost.
                    // Then commit so we do not get stuck replaying a broken message forever.
                    // Operators can inspect and replay DLQ messages manually after fixing the root cause.
                    logger.LogError(
                        "[{Stage}] CU {CuId} all {Max} retries exhausted — routing original message to DLQ {Topic}",
                        StageName, CuId, options.Value.RetryAttempts, DlqTopic);

                    try
                    {
                        // Let the subclass produce its structured StageFailedEvent first —
                        // this fires exactly once (not once per retry attempt).
                        await OnDlqAsync(consumed.Value, lastException!, ct).ConfigureAwait(false);

                        await dlqProducer.ProduceAsync(DlqTopic, consumed.Value, ct).ConfigureAwait(false);
                        logger.LogWarning(
                            "[{Stage}] CU {CuId} original message written to DLQ {Topic} — committing offset",
                            StageName, CuId, DlqTopic);
                        consumer.Commit();
                        logger.LogDebug(
                            "[{Stage}] CU {CuId} offset committed after DLQ route",
                            StageName, CuId);
                    }
                    catch (Exception dlqEx) when (dlqEx is not OperationCanceledException)
                    {
                        // DLQ produce or commit failed — do NOT commit the offset so Kafka
                        // re-delivers this message on the next cycle. Log at Critical so
                        // operators know a message may be stuck until the DLQ broker recovers.
                        logger.LogCritical(
                            dlqEx,
                            "[{Stage}] CU {CuId} FAILED to write to DLQ {Topic} — offset NOT committed; message will be re-delivered",
                            StageName, CuId, DlqTopic);
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // STEP 7: Graceful shutdown — the application host is stopping.
                // Re-throw so the Task transitions to Canceled (not RanToCompletion).
                // In .NET 8, BackgroundService only suppresses StopApplication() when the
                // task is Canceled; a normal return (RanToCompletion) triggers it again,
                // which would cascade-cancel all other hosted services and Kestrel.
                logger.LogInformation("[{Stage}] CU {CuId} shutting down gracefully", StageName, CuId);
                throw;
            }
            catch (Exception ex)
            {
                // Unexpected error outside the retry loop (e.g. network error on Consume,
                // or a spurious OperationCanceledException from librdkafka that is NOT
                // caused by ct being cancelled).
                // Log and pause briefly before retrying — avoids a CPU-spinning tight loop
                // on persistent broker errors, while keeping the service alive.
                logger.LogError(
                    ex,
                    "[{Stage}] CU {CuId} unexpected error in consume loop ({ExceptionType}) — pausing 5s before retry",
                    StageName, CuId, ex.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(5), ct).ConfigureAwait(false);
            }
        }

        logger.LogInformation("[{Stage}] CU {CuId} listener loop exited", StageName, CuId);
    }
}
