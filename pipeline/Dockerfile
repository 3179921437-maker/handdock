# handdock/sci — 科研计算基础镜像（arm64 原生优先）
# 用法: docker build -t handdock/sci:1 tools/dock/sci
FROM mambaorg/micromamba:1.5.10

USER root
RUN apt-get update \
 && apt-get install -y --no-install-recommends ca-certificates curl git procps \
 && rm -rf /var/lib/apt/lists/*

COPY --chown=$MAMBA_USER:$MAMBA_USER env.yml /tmp/env.yml
RUN micromamba install -y -n base -f /tmp/env.yml \
 && micromamba clean -a -y

USER root
# Debian 的 /etc/profile 会把 PATH 重置成默认值，login shell 里 vina/obabel 就丢了；
# 用 profile.d 兜住。放在 install 之后，前面的层缓存不受影响。
RUN printf '%s\n' 'export PATH=/opt/conda/bin:$PATH' > /etc/profile.d/00-conda.sh

USER $MAMBA_USER
# bash -lc 会重置 PATH，显式补上 conda 的 bin（vina/obabel 都在这）
ENV PATH=/opt/conda/bin:$PATH
WORKDIR /work
SHELL ["/bin/bash", "-lc"]
CMD ["python", "-c", "import rdkit, openbabel, numpy; print('sci ok', rdkit.__version__)"]
